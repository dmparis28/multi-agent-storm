namespace AgentPlatform.Functions.Api;

using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using AgentPlatform.Core.Interfaces;
using AgentPlatform.Shared.Models;
using AgentPlatform.Shared.DTOs;
using TaskStatus = AgentPlatform.Shared.Models.TaskStatus;

public class TaskFunctions
{
    private readonly ITaskRepository _taskRepository;
    private readonly IAgentOrchestrator _orchestrator;
    private readonly IBudgetService _budgetService;
    private readonly ILogger<TaskFunctions> _logger;

    public TaskFunctions(
        ITaskRepository taskRepository,
        IAgentOrchestrator orchestrator,
        IBudgetService budgetService,
        ILogger<TaskFunctions> logger)
    {
        _taskRepository = taskRepository;
        _orchestrator = orchestrator;
        _budgetService = budgetService;
        _logger = logger;
    }

    // Static helper for ProjectFunctions
    public static List<TaskResponse> GetTasksForProject(string projectId)
    {
        var repo = InMemoryTaskRepository.SharedInstance;
        if (repo == null) return new List<TaskResponse>();
        var tasks = repo.GetByProjectIdAsync(projectId).Result;
        return tasks.Select(MapToResponse).ToList();
    }

    // Static method to add a task (for cross-function usage)
    public static void AddTask(AgentTask task)
    {
        var repo = InMemoryTaskRepository.SharedInstance;
        repo?.CreateAsync(task).Wait();
    }

    // Static method to get task by ID
    public static AgentTask? GetTaskById(string taskId)
    {
        var repo = InMemoryTaskRepository.SharedInstance;
        if (repo == null) return null;
        return repo.GetByIdAsync(taskId, "system").Result;
    }

    // Static method to update task
    public static void UpdateTask(AgentTask task)
    {
        var repo = InMemoryTaskRepository.SharedInstance;
        repo?.UpdateAsync(task).Wait();
    }

    [Function("CreateTask")]
    public async Task<HttpResponseData> CreateTask(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "tasks")] HttpRequestData req)
    {
        _logger.LogInformation("CreateTask called");
        
        var userId = GetUserId(req);
        _logger.LogInformation("UserId: {UserId}", userId);
        
        if (string.IsNullOrEmpty(userId))
            return await CreateUnauthorizedResponse(req);

        var body = await new StreamReader(req.Body).ReadToEndAsync();
        _logger.LogInformation("Request body: {Body}", body);
        
        var request = JsonSerializer.Deserialize<CreateTaskRequest>(body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (request == null)
            return await CreateBadRequestResponse(req, "Invalid request body");

        // Check budget
        if (!await _budgetService.CanProcessTaskAsync(userId, 0.10m))
            return await CreateErrorResponse(req, HttpStatusCode.PaymentRequired, "Budget limit reached");

        var task = new AgentTask
        {
            UserId = userId,
            ProjectId = request.ProjectId,
            Title = request.Title,
            Description = request.Description,
            Priority = request.Priority,
            TechStack = request.TechStack,
            Status = TaskStatus.Pending,
            EstimatedCost = 0.10m,
            Attachments = (request.Attachments ?? new List<FileAttachment>()).Select(a => new TaskAttachment
            {
                FileName = a.FileName,
                ContentType = a.ContentType,
                Content = a.Base64Content
            }).ToList()
        };

        var created = await _taskRepository.CreateAsync(task);
        
        // If task belongs to a project, add it to the project
        if (!string.IsNullOrEmpty(request.ProjectId))
        {
            var project = ProjectFunctions.GetProjectById(request.ProjectId);
            if (project != null)
            {
                var taskIds = project.TaskIds.ToList();
                taskIds.Add(created.Id);
                ProjectFunctions.UpdateProject(project with { TaskIds = taskIds });
            }
        }

        // Run triage synchronously
        Console.WriteLine($"[TASK] Starting triage for {created.Id}");
        try
        {
            var updatedTask = created with { Status = TaskStatus.InProgress, StartedAt = DateTime.UtcNow };
            await _taskRepository.UpdateAsync(updatedTask);

            // Run triage
            Console.WriteLine("[TASK] Running triage...");
            var (triageResponse, proposedAgents) = await _orchestrator.ProcessTriageAsync(updatedTask);
            Console.WriteLine($"[TASK] Triage done: {proposedAgents.Count} agents proposed");

            // Set to AwaitingApproval with triage plan
            var awaitingTask = updatedTask with
            {
                Status = triageResponse.Success ? TaskStatus.AwaitingApproval : TaskStatus.Failed,
                TriagePlan = triageResponse.Response,
                ProposedAgents = proposedAgents,
                ActualCost = triageResponse.Cost,
                Error = triageResponse.Success ? null : triageResponse.Response
            };
            await _taskRepository.UpdateAsync(awaitingTask);
            created = awaitingTask;
            Console.WriteLine($"[TASK] Task {created.Id} ready for approval");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[TASK] Triage error: {ex.Message}");
            _logger.LogError(ex, "Error processing triage for task {TaskId}", created.Id);
            created = created with { Status = TaskStatus.Failed, Error = ex.Message };
            await _taskRepository.UpdateAsync(created);
        }

        var responseData = req.CreateResponse(HttpStatusCode.Created);
        await responseData.WriteAsJsonAsync(MapToResponse(created));
        return responseData;
    }

    [Function("ApproveTask")]
    public async Task<HttpResponseData> ApproveTask(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "tasks/{taskId}/approve")] HttpRequestData req,
        string taskId)
    {
        var userId = GetUserId(req);
        if (string.IsNullOrEmpty(userId))
            return await CreateUnauthorizedResponse(req);

        var task = await _taskRepository.GetByIdAsync(taskId, userId);
        if (task == null)
            return await CreateNotFoundResponse(req);

        if (task.Status != TaskStatus.AwaitingApproval)
            return await CreateBadRequestResponse(req, "Task is not awaiting approval");

        // Parse optional agent selection from body
        var body = await new StreamReader(req.Body).ReadToEndAsync();
        List<AgentType>? selectedAgents = null;
        
        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                var approvalRequest = JsonSerializer.Deserialize<ApproveTaskRequest>(body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                selectedAgents = approvalRequest?.SelectedAgents;
            }
            catch { }
        }

        // Use selected agents or fall back to proposed agents
        var agentsToRun = selectedAgents?.Any() == true ? selectedAgents : task.ProposedAgents;

        // Auto-create a project if task doesn't have one
        string projectId = task.ProjectId ?? "";
        if (string.IsNullOrEmpty(projectId))
        {
            var newProject = new Project
            {
                Id = Guid.NewGuid().ToString(),
                Name = task.Title.Length > 50 ? task.Title.Substring(0, 50) + "..." : task.Title,
                Description = task.Description,
                TechStack = task.TechStack ?? "vanilla",
                Status = ProjectStatus.Active,
                UserId = userId,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            ProjectFunctions.AddProject(newProject);
            projectId = newProject.Id;
            task = task with { ProjectId = projectId };
            Console.WriteLine($"[TASK] Auto-created project {projectId} for task {taskId}");
        }

        // Update status to approved/in-progress
        var approvedTask = task with { Status = TaskStatus.Approved, ProjectId = projectId };
        await _taskRepository.UpdateAsync(approvedTask);

        // Run approved agents synchronously
        Console.WriteLine($"[TASK] Approving task {taskId} with agents: {string.Join(", ", agentsToRun)}");
        AgentTask finalTask = approvedTask;
        List<ProjectFile> parsedFiles = new();
        
        try
        {
            var inProgressTask = approvedTask with { Status = TaskStatus.InProgress };
            await _taskRepository.UpdateAsync(inProgressTask);

            Console.WriteLine("[TASK] Running agents...");
            var response = await _orchestrator.ProcessApprovedTaskAsync(inProgressTask, agentsToRun);
            Console.WriteLine($"[TASK] Agents done: Success={response.Success}, ResponseLen={response.Response?.Length ?? 0}");

            // Extract agent outputs from metadata
            var agentOutputs = new Dictionary<AgentType, AgentContribution>();
            if (response.Metadata.TryGetValue("agentOutputs", out var outputsObj) && outputsObj is Dictionary<string, AgentContribution> outputs)
            {
                agentOutputs = outputs.ToDictionary(kvp => Enum.Parse<AgentType>(kvp.Key), kvp => kvp.Value);
            }

            // Parse files from response
            parsedFiles = ParseFilesFromResponse(response.Response ?? "");
            Console.WriteLine($"[TASK] Parsed {parsedFiles.Count} files from response");

            // Update project with files and agent contributions
            var project = ProjectFunctions.GetProjectById(projectId);
            if (project != null)
            {
                var updatedFiles = project.Files.ToList();
                foreach (var file in parsedFiles)
                {
                    var existing = updatedFiles.FindIndex(f => f.Path == file.Path);
                    if (existing >= 0)
                        updatedFiles[existing] = file;
                    else
                        updatedFiles.Add(file);
                }

                // Merge agent contributions
                var updatedContributions = new Dictionary<AgentType, AgentContribution>(project.AgentContributions);
                foreach (var output in agentOutputs)
                {
                    updatedContributions[output.Key] = output.Value;
                }

                ProjectFunctions.UpdateProject(project with 
                { 
                    Files = updatedFiles,
                    AgentContributions = updatedContributions
                });
                Console.WriteLine($"[TASK] Updated project with {updatedFiles.Count} files");
            }

            finalTask = inProgressTask with
            {
                Status = response.Success ? TaskStatus.Completed : TaskStatus.Failed,
                CompletedAt = DateTime.UtcNow,
                Result = response.Response,
                ActualCost = task.ActualCost + response.Cost,
                AgentOutputs = agentOutputs,
                ProjectId = projectId
            };
            await _taskRepository.UpdateAsync(finalTask);
            Console.WriteLine($"[TASK] Task {taskId} completed - Result length: {finalTask.Result?.Length ?? 0}, Files: {parsedFiles.Count}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[TASK] Error: {ex.Message}");
            _logger.LogError(ex, "Error processing approved task {TaskId}", taskId);
            finalTask = approvedTask with { Status = TaskStatus.Failed, Error = ex.Message };
            await _taskRepository.UpdateAsync(finalTask);
        }

        Console.WriteLine($"[TASK] Returning response - Status: {finalTask.Status}, ProjectId: {projectId}");
        var responseData = req.CreateResponse(HttpStatusCode.OK);
        var taskResponse = MapToResponse(finalTask);
        
        // Add project info to guide user
        await responseData.WriteAsJsonAsync(new 
        {
            taskResponse.Id,
            taskResponse.Title,
            taskResponse.Description,
            taskResponse.AssignedAgent,
            taskResponse.Status,
            taskResponse.Priority,
            taskResponse.CreatedAt,
            taskResponse.CompletedAt,
            taskResponse.TriagePlan,
            taskResponse.ProposedAgents,
            taskResponse.Result,
            taskResponse.Cost,
            taskResponse.TechStack,
            taskResponse.AgentOutputs,
            taskResponse.Progress,
            ProjectId = projectId,
            FileCount = parsedFiles.Count,
            Files = parsedFiles.Select(f => new { f.Path, f.Name, f.Language }).ToList()
        });
        return responseData;
    }

    // Parse files from agent response
    private static List<ProjectFile> ParseFilesFromResponse(string response)
    {
        var files = new List<ProjectFile>();
        var regex = new System.Text.RegularExpressions.Regex(
            @"//\s*FILE:\s*([^\n\r]+?)[\n\r]+([\s\S]*?)(?=//\s*FILE:|$)",
            System.Text.RegularExpressions.RegexOptions.Multiline
        );
        
        foreach (System.Text.RegularExpressions.Match match in regex.Matches(response))
        {
            var path = match.Groups[1].Value.Trim().TrimStart('.', '/', '\\');
            var content = match.Groups[2].Value.Trim();
            
            // Clean code block markers
            content = System.Text.RegularExpressions.Regex.Replace(content, @"^```\w*\s*\n?", "");
            content = System.Text.RegularExpressions.Regex.Replace(content, @"\n?```\s*$", "");
            
            if (!string.IsNullOrWhiteSpace(path) && !string.IsNullOrWhiteSpace(content))
            {
                var ext = System.IO.Path.GetExtension(path).ToLower();
                var language = ext switch
                {
                    ".html" => "html", ".css" => "css", ".js" => "javascript",
                    ".ts" => "typescript", ".tsx" => "typescript", ".jsx" => "javascript",
                    ".vue" => "vue", ".py" => "python", ".cs" => "csharp",
                    ".json" => "json", ".md" => "markdown", _ => "plaintext"
                };
                
                files.Add(new ProjectFile
                {
                    Path = path,
                    Name = System.IO.Path.GetFileName(path),
                    Content = content.Trim(),
                    Language = language,
                    CreatedBy = AgentType.FrontendDev
                });
            }
        }
        
        // Also parse code blocks if no FILE markers
        if (files.Count == 0)
        {
            var blockRegex = new System.Text.RegularExpressions.Regex(
                @"```(\w+)?\s*\n([\s\S]*?)```",
                System.Text.RegularExpressions.RegexOptions.Multiline
            );
            int idx = 1;
            foreach (System.Text.RegularExpressions.Match match in blockRegex.Matches(response))
            {
                var lang = match.Groups[1].Value.ToLower();
                var content = match.Groups[2].Value.Trim();
                if (string.IsNullOrWhiteSpace(content) || content.Length < 20) continue;
                
                var (path, language) = lang switch
                {
                    "html" => ($"index{(idx == 1 ? "" : idx.ToString())}.html", "html"),
                    "css" => ($"css/style{(idx == 1 ? "" : idx.ToString())}.css", "css"),
                    "javascript" or "js" => ($"js/app{(idx == 1 ? "" : idx.ToString())}.js", "javascript"),
                    "jsx" => ($"src/components/Component{idx}.jsx", "javascript"),
                    "tsx" => ($"src/components/Component{idx}.tsx", "typescript"),
                    "vue" => ($"src/components/Component{idx}.vue", "vue"),
                    "python" or "py" => ($"src/main{(idx == 1 ? "" : idx.ToString())}.py", "python"),
                    _ => ($"file{idx}.txt", "plaintext")
                };
                
                files.Add(new ProjectFile
                {
                    Path = path,
                    Name = System.IO.Path.GetFileName(path),
                    Content = content,
                    Language = language,
                    CreatedBy = AgentType.FrontendDev
                });
                idx++;
            }
        }
        
        return files;
    }

    [Function("RejectTask")]
    public async Task<HttpResponseData> RejectTask(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "tasks/{taskId}/reject")] HttpRequestData req,
        string taskId)
    {
        var userId = GetUserId(req);
        if (string.IsNullOrEmpty(userId))
            return await CreateUnauthorizedResponse(req);

        var task = await _taskRepository.GetByIdAsync(taskId, userId);
        if (task == null)
            return await CreateNotFoundResponse(req);

        if (task.Status != TaskStatus.AwaitingApproval)
            return await CreateBadRequestResponse(req, "Task is not awaiting approval");

        var rejectedTask = task with { Status = TaskStatus.Cancelled };
        await _taskRepository.UpdateAsync(rejectedTask);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(MapToResponse(rejectedTask));
        return response;
    }

    [Function("GetTask")]
    public async Task<HttpResponseData> GetTask(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "tasks/{taskId}")] HttpRequestData req,
        string taskId)
    {
        var userId = GetUserId(req);
        if (string.IsNullOrEmpty(userId))
            return await CreateUnauthorizedResponse(req);

        var task = await _taskRepository.GetByIdAsync(taskId, userId);
        if (task == null)
            return await CreateNotFoundResponse(req);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(MapToResponse(task));
        return response;
    }

    [Function("GetTasks")]
    public async Task<HttpResponseData> GetTasks(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "tasks")] HttpRequestData req)
    {
        var userId = GetUserId(req);
        if (string.IsNullOrEmpty(userId))
            return await CreateUnauthorizedResponse(req);

        var page = int.TryParse(req.Query["page"], out var p) ? p : 1;
        var pageSize = int.TryParse(req.Query["pageSize"], out var ps) ? ps : 20;

        var tasks = await _taskRepository.GetByUserIdAsync(userId, page, pageSize);
        var totalCount = await _taskRepository.GetCountByUserIdAsync(userId);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new TaskListResponse
        {
            Tasks = tasks.Select(MapToResponse).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        });
        return response;
    }

    [Function("CancelTask")]
    public async Task<HttpResponseData> CancelTask(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "tasks/{taskId}/cancel")] HttpRequestData req,
        string taskId)
    {
        var userId = GetUserId(req);
        if (string.IsNullOrEmpty(userId))
            return await CreateUnauthorizedResponse(req);

        var task = await _taskRepository.GetByIdAsync(taskId, userId);
        if (task == null)
            return await CreateNotFoundResponse(req);

        if (task.Status == TaskStatus.Completed || task.Status == TaskStatus.Failed)
            return await CreateBadRequestResponse(req, "Cannot cancel completed or failed task");

        var updated = task with { Status = TaskStatus.Cancelled };
        await _taskRepository.UpdateAsync(updated);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(MapToResponse(updated));
        return response;
    }

    private static string? GetUserId(HttpRequestData req)
    {
        if (req.Headers.TryGetValues("X-User-Id", out var values))
            return values.FirstOrDefault();
        return null;
    }

    private static TaskResponse MapToResponse(AgentTask task) => new()
    {
        Id = task.Id,
        Title = task.Title,
        Description = task.Description,
        AssignedAgent = task.AssignedAgent,
        Status = task.Status,
        Priority = task.Priority,
        CreatedAt = task.CreatedAt,
        CompletedAt = task.CompletedAt,
        TriagePlan = task.TriagePlan,
        ProposedAgents = task.ProposedAgents,
        Result = task.Result,
        Cost = task.ActualCost,
        TechStack = task.TechStack,
        AgentOutputs = task.AgentOutputs?.ToDictionary(
            kvp => kvp.Key.ToString(),
            kvp => kvp.Value.FullResponse
        ),
        Progress = task.Progress != null ? new TaskProgressResponse
        {
            Percentage = task.Progress.Percentage,
            Stage = task.Progress.Stage,
            Message = task.Progress.Message,
            CurrentAgent = task.Progress.CurrentAgent,
            CompletedAgents = task.Progress.CompletedAgents,
            TotalAgents = task.Progress.TotalAgents,
            CompletedSteps = task.Progress.CompletedSteps
        } : new TaskProgressResponse()
    };

    private static async Task<HttpResponseData> CreateUnauthorizedResponse(HttpRequestData req)
    {
        var response = req.CreateResponse(HttpStatusCode.Unauthorized);
        await response.WriteAsJsonAsync(new ApiError { Code = "UNAUTHORIZED", Message = "Authentication required" });
        return response;
    }

    private static async Task<HttpResponseData> CreateNotFoundResponse(HttpRequestData req)
    {
        var response = req.CreateResponse(HttpStatusCode.NotFound);
        await response.WriteAsJsonAsync(new ApiError { Code = "NOT_FOUND", Message = "Resource not found" });
        return response;
    }

    private static async Task<HttpResponseData> CreateBadRequestResponse(HttpRequestData req, string message)
    {
        var response = req.CreateResponse(HttpStatusCode.BadRequest);
        await response.WriteAsJsonAsync(new ApiError { Code = "BAD_REQUEST", Message = message });
        return response;
    }

    private static async Task<HttpResponseData> CreateErrorResponse(HttpRequestData req, HttpStatusCode status, string message)
    {
        var response = req.CreateResponse(status);
        await response.WriteAsJsonAsync(new ApiError { Code = status.ToString(), Message = message });
        return response;
    }
}

public record ApproveTaskRequest
{
    public List<AgentType>? SelectedAgents { get; init; }
}
