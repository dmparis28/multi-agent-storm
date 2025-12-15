namespace AgentPlatform.Functions.Api;

using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using AgentPlatform.Shared.Models;
using AgentPlatform.Shared.DTOs;
using AgentPlatform.Core.Interfaces;

public class ProjectFunctions
{
    private readonly ILogger<ProjectFunctions> _logger;
    private readonly IAgentOrchestrator _orchestrator;
    
    // In-memory store (replace with repository in production)
    private static readonly Dictionary<string, Project> _projects = new();

    public ProjectFunctions(ILogger<ProjectFunctions> logger, IAgentOrchestrator orchestrator)
    {
        _logger = logger;
        _orchestrator = orchestrator;
    }

    [Function("GetProjects")]
    public async Task<HttpResponseData> GetProjects(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "projects")] HttpRequestData req)
    {
        var projects = _projects.Values
            .OrderByDescending(p => p.UpdatedAt)
            .Select(p => new ProjectListResponse
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                TechStack = p.TechStack,
                Status = p.Status,
                TaskCount = p.TaskIds.Count,
                FileCount = p.Files.Count,
                UpdatedAt = p.UpdatedAt
            })
            .ToList();

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(projects);
        return response;
    }

    [Function("GetProject")]
    public async Task<HttpResponseData> GetProject(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "projects/{id}")] HttpRequestData req,
        string id)
    {
        if (!_projects.TryGetValue(id, out var project))
        {
            var notFound = req.CreateResponse(HttpStatusCode.NotFound);
            await notFound.WriteAsJsonAsync(new { error = "Project not found" });
            return notFound;
        }

        // Get tasks for this project
        var tasks = TaskFunctions.GetTasksForProject(id);

        var projectResponse = new ProjectResponse
        {
            Id = project.Id,
            Name = project.Name,
            Description = project.Description,
            TechStack = project.TechStack,
            Status = project.Status,
            Tasks = tasks,
            Files = project.Files.Select(f => new ProjectFileResponse
            {
                Id = f.Id,
                Path = f.Path,
                Name = f.Name,
                Content = f.Content,
                Language = f.Language,
                CreatedBy = f.CreatedBy.ToString(),
                UpdatedAt = f.UpdatedAt
            }).ToList(),
            AgentContributions = project.AgentContributions.ToDictionary(
                kvp => kvp.Key.ToString(),
                kvp => new AgentContributionResponse
                {
                    Agent = kvp.Value.Agent.ToString(),
                    Summary = kvp.Value.Summary,
                    FullResponse = kvp.Value.FullResponse,
                    FilesCreated = kvp.Value.FilesCreated,
                    FilesModified = kvp.Value.FilesModified,
                    Cost = kvp.Value.Cost,
                    Timestamp = kvp.Value.Timestamp,
                    Success = kvp.Value.Success,
                    Error = kvp.Value.Error
                }
            ),
            CreatedAt = project.CreatedAt,
            UpdatedAt = project.UpdatedAt
        };

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(projectResponse);
        return response;
    }

    [Function("CreateProject")]
    public async Task<HttpResponseData> CreateProject(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "projects")] HttpRequestData req)
    {
        _logger.LogInformation("CreateProject called");
        
        var body = await new StreamReader(req.Body).ReadToEndAsync();
        _logger.LogInformation("Request body: {Body}", body);
        
        var request = JsonSerializer.Deserialize<CreateProjectRequest>(body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (request == null || string.IsNullOrEmpty(request.Name))
        {
            _logger.LogWarning("Invalid request - name is required");
            var badResponse = req.CreateResponse(HttpStatusCode.BadRequest);
            await badResponse.WriteAsJsonAsync(new { error = "Project name is required" });
            return badResponse;
        }

        var project = new Project
        {
            Name = request.Name,
            Description = request.Description,
            TechStack = request.TechStack,
            Files = GenerateInitialFileStructure(request.TechStack)
        };

        _projects[project.Id] = project;
        _logger.LogInformation("Project created: {ProjectId} - {Name}", project.Id, project.Name);

        // Create an initial task to scaffold the project with agents
        var taskDescription = string.IsNullOrEmpty(request.Description)
            ? $"Initialize and scaffold a new {request.TechStack} project called '{request.Name}'. Create the basic file structure and starter code."
            : request.Description;

        var initialTask = new AgentTask
        {
            Title = $"Initialize {request.Name}",
            Description = taskDescription,
            Status = TaskStatus.Pending,
            Priority = TaskPriority.High,
            ProjectId = project.Id,
            UserId = "default-user",
            TechStack = request.TechStack,
            CreatedAt = DateTime.UtcNow
        };

        // Add task to repository
        _logger.LogInformation("Adding task to repository...");
        TaskFunctions.AddTask(initialTask);
        _logger.LogInformation("Task added: {TaskId}", initialTask.Id);
        
        // Update project with task reference
        var taskIds = new List<string>(project.TaskIds) { initialTask.Id };
        _projects[project.Id] = project with { TaskIds = taskIds };

        _logger.LogInformation("Initial task created: {TaskId} for project {ProjectId}", initialTask.Id, project.Id);

        // Capture for background task
        var orchestrator = _orchestrator;
        var projectId = project.Id;
        var techStack = request.TechStack;
        var taskId = initialTask.Id;

        // Run synchronously - background tasks don't work reliably in Azure Functions
        Console.WriteLine($"[PROJECT] Starting SYNCHRONOUS workflow for {taskId}");
        await RunBuildWorkflowAsync(orchestrator, initialTask, projectId);
        Console.WriteLine($"[PROJECT] Workflow complete for {taskId}");

        // Get updated file count
        var fileCount = _projects.TryGetValue(projectId, out var updatedProject) ? updatedProject.Files.Count : project.Files.Count;

        // Return after workflow completes
        _logger.LogInformation("CreateProject returning after workflow for task {TaskId}", taskId);
        
        var response = req.CreateResponse(HttpStatusCode.Created);
        await response.WriteAsJsonAsync(new ProjectListResponse
        {
            Id = project.Id,
            Name = project.Name,
            Description = project.Description,
            TechStack = project.TechStack,
            Status = project.Status,
            TaskCount = 1,
            FileCount = fileCount,
            UpdatedAt = DateTime.UtcNow
        });
        return response;
    }

    // Separate async method for background workflow
    private async Task RunBuildWorkflowAsync(IAgentOrchestrator orchestrator, AgentTask initialTask, string projectId)
    {
        var taskId = initialTask.Id;
        Console.WriteLine($"[PROJECT] ========== BACKGROUND STARTED for {taskId} ==========");
        var currentTask = initialTask;
        var completedSteps = new List<string>();

        // Helper to update progress
        void UpdateProgress(int pct, string stage, string msg, string? agent = null, int completed = 0, int total = 0)
        {
            currentTask = currentTask with
            {
                Progress = new TaskProgress
                {
                    Percentage = pct,
                    Stage = stage,
                    Message = msg,
                    CurrentAgent = agent,
                    CompletedAgents = completed,
                    TotalAgents = total,
                    CompletedSteps = new List<string>(completedSteps)
                }
            };
            TaskFunctions.UpdateTask(currentTask);
            Console.WriteLine($"[PROJECT] Progress: {pct}% - {stage} - {msg}");
        }

        try
        {
            // Step 1: Initialize (5%)
            currentTask = currentTask with { Status = TaskStatus.InProgress, StartedAt = DateTime.UtcNow };
            UpdateProgress(5, "Initializing", "Setting up project environment...");

            // Step 2: Analyzing (10%)
            completedSteps.Add("✓ Project initialized");
            UpdateProgress(10, "Analyzing", "AI is analyzing your requirements...", "Triage", 0, 1);
            Console.WriteLine("[PROJECT] Running triage...");
            
            var (triageResponse, proposedAgents) = await orchestrator.ProcessTriageAsync(currentTask);
            Console.WriteLine($"[PROJECT] Triage done: {proposedAgents.Count} agents proposed");

            if (!proposedAgents.Any())
            {
                proposedAgents = new List<AgentType> { AgentType.FrontendDev };
                Console.WriteLine("[PROJECT] Using default: FrontendDev");
            }

            // Step 3: Planning (20%)
            completedSteps.Add("✓ Requirements analyzed");
            currentTask = currentTask with
            {
                TriagePlan = triageResponse.Response,
                ProposedAgents = proposedAgents,
                ActualCost = triageResponse.Cost
            };
            UpdateProgress(20, "Planning", $"Plan: {string.Join(", ", proposedAgents)}", null, 0, proposedAgents.Count);
            
            // Step 4-8: Run each agent (25-80%)
            completedSteps.Add($"✓ Plan: {string.Join(", ", proposedAgents)}");
            var allFiles = new List<ProjectFile>();
            var fileParser = new AgentPlatform.Core.Services.FileParserService();
            var totalCost = triageResponse.Cost;
            
            for (int i = 0; i < proposedAgents.Count; i++)
            {
                var agent = proposedAgents[i];
                var agentPct = 25 + (int)(55.0 * (i + 0.5) / proposedAgents.Count);
                
                UpdateProgress(agentPct, "Building", $"{agent} generating code...", agent.ToString(), i, proposedAgents.Count);
                Console.WriteLine($"[PROJECT] Running agent {i+1}/{proposedAgents.Count}: {agent}");

                try
                {
                    var agentResponse = await orchestrator.RouteToAgentAsync(currentTask, agent);
                    totalCost += agentResponse.Cost;
                    
                    // Parse files
                    var agentFiles = fileParser.ParseFilesFromResponse(agentResponse.Response, agent);
                    allFiles.AddRange(agentFiles);
                    
                    completedSteps.Add($"✓ {agent}: {agentFiles.Count} files");
                    Console.WriteLine($"[PROJECT] {agent} created {agentFiles.Count} files");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[PROJECT] Agent {agent} error: {ex.Message}");
                    completedSteps.Add($"⚠ {agent}: {ex.Message}");
                }
            }

            // Step 9: Saving (85%)
            UpdateProgress(85, "Saving", $"Saving {allFiles.Count} files...", null, proposedAgents.Count, proposedAgents.Count);
            Console.WriteLine($"[PROJECT] Saving {allFiles.Count} files to project");

            // Update project with files
            if (_projects.TryGetValue(projectId, out var proj))
            {
                var updatedFiles = proj.Files.ToList();
                foreach (var file in allFiles)
                {
                    var idx = updatedFiles.FindIndex(f => f.Path == file.Path);
                    if (idx >= 0) updatedFiles[idx] = file;
                    else updatedFiles.Add(file);
                }
                _projects[projectId] = proj with { Files = updatedFiles, UpdatedAt = DateTime.UtcNow };
            }

            // Step 10: Complete (100%)
            completedSteps.Add($"✓ Saved {allFiles.Count} files");
            currentTask = currentTask with
            {
                Status = TaskStatus.Completed,
                CompletedAt = DateTime.UtcNow,
                ActualCost = totalCost,
                Progress = new TaskProgress
                {
                    Percentage = 100,
                    Stage = "Complete",
                    Message = $"Generated {allFiles.Count} files!",
                    CompletedAgents = proposedAgents.Count,
                    TotalAgents = proposedAgents.Count,
                    CompletedSteps = completedSteps
                }
            };
            TaskFunctions.UpdateTask(currentTask);
            Console.WriteLine($"[PROJECT] ========== COMPLETE: {allFiles.Count} files ==========");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[PROJECT] ========== ERROR: {ex.Message} ==========");
            Console.WriteLine($"[PROJECT] Stack: {ex.StackTrace}");
            completedSteps.Add($"✗ Error: {ex.Message}");
            currentTask = currentTask with
            {
                Status = TaskStatus.Failed,
                Error = ex.Message,
                Progress = new TaskProgress
                {
                    Percentage = 0,
                    Stage = "Failed",
                    Message = ex.Message,
                    CompletedSteps = completedSteps
                }
            };
            TaskFunctions.UpdateTask(currentTask);
        }
    }

    [Function("UpdateProjectFiles")]
    public async Task<HttpResponseData> UpdateProjectFiles(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "projects/{id}/files")] HttpRequestData req,
        string id)
    {
        if (!_projects.TryGetValue(id, out var project))
        {
            var notFound = req.CreateResponse(HttpStatusCode.NotFound);
            await notFound.WriteAsJsonAsync(new { error = "Project not found" });
            return notFound;
        }

        var body = await new StreamReader(req.Body).ReadToEndAsync();
        var files = JsonSerializer.Deserialize<List<ProjectFile>>(body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (files != null)
        {
            var updatedFiles = project.Files.ToList();
            foreach (var file in files)
            {
                var existing = updatedFiles.FirstOrDefault(f => f.Path == file.Path);
                if (existing != null)
                {
                    updatedFiles.Remove(existing);
                }
                updatedFiles.Add(file with { UpdatedAt = DateTime.UtcNow });
            }

            _projects[id] = project with 
            { 
                Files = updatedFiles,
                UpdatedAt = DateTime.UtcNow
            };
        }

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new { message = "Files updated" });
        return response;
    }

    [Function("UpdateAgentContribution")]
    public async Task<HttpResponseData> UpdateAgentContribution(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "projects/{id}/agents/{agentType}")] HttpRequestData req,
        string id,
        string agentType)
    {
        if (!_projects.TryGetValue(id, out var project))
        {
            var notFound = req.CreateResponse(HttpStatusCode.NotFound);
            await notFound.WriteAsJsonAsync(new { error = "Project not found" });
            return notFound;
        }

        if (!Enum.TryParse<AgentType>(agentType, true, out var agent))
        {
            var badResponse = req.CreateResponse(HttpStatusCode.BadRequest);
            await badResponse.WriteAsJsonAsync(new { error = "Invalid agent type" });
            return badResponse;
        }

        var body = await new StreamReader(req.Body).ReadToEndAsync();
        var contribution = JsonSerializer.Deserialize<AgentContribution>(body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (contribution != null)
        {
            var contributions = new Dictionary<AgentType, AgentContribution>(project.AgentContributions);
            contributions[agent] = contribution;

            _projects[id] = project with 
            { 
                AgentContributions = contributions,
                UpdatedAt = DateTime.UtcNow
            };
        }

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new { message = "Agent contribution updated" });
        return response;
    }

    [Function("DeleteProject")]
    public async Task<HttpResponseData> DeleteProject(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "projects/{id}")] HttpRequestData req,
        string id)
    {
        if (!_projects.ContainsKey(id))
        {
            var notFound = req.CreateResponse(HttpStatusCode.NotFound);
            await notFound.WriteAsJsonAsync(new { error = "Project not found" });
            return notFound;
        }

        _projects.Remove(id);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new { message = "Project deleted" });
        return response;
    }

    // Helper to get project by ID (for other functions)
    public static Project? GetProjectById(string id)
    {
        _projects.TryGetValue(id, out var project);
        return project;
    }

    // Helper to update project
    public static void UpdateProject(Project project)
    {
        _projects[project.Id] = project with { UpdatedAt = DateTime.UtcNow };
    }

    // Helper to add new project
    public static void AddProject(Project project)
    {
        _projects[project.Id] = project;
    }

    // Generate initial file structure based on tech stack
    private List<ProjectFile> GenerateInitialFileStructure(string techStack)
    {
        var files = new List<ProjectFile>();
        
        switch (techStack.ToLower())
        {
            case "react":
            case "nextjs":
                files.AddRange(new[]
                {
                    new ProjectFile { Path = "src/App.tsx", Name = "App.tsx", Language = "typescript", Content = "// Main App component" },
                    new ProjectFile { Path = "src/index.tsx", Name = "index.tsx", Language = "typescript", Content = "// Entry point" },
                    new ProjectFile { Path = "src/components/.gitkeep", Name = ".gitkeep", Language = "plaintext", Content = "" },
                    new ProjectFile { Path = "src/styles/globals.css", Name = "globals.css", Language = "css", Content = "/* Global styles */" },
                    new ProjectFile { Path = "package.json", Name = "package.json", Language = "json", Content = "{}" },
                    new ProjectFile { Path = "README.md", Name = "README.md", Language = "markdown", Content = "# Project" }
                });
                break;
            case "vue":
                files.AddRange(new[]
                {
                    new ProjectFile { Path = "src/App.vue", Name = "App.vue", Language = "vue", Content = "<!-- Main App component -->" },
                    new ProjectFile { Path = "src/main.ts", Name = "main.ts", Language = "typescript", Content = "// Entry point" },
                    new ProjectFile { Path = "src/components/.gitkeep", Name = ".gitkeep", Language = "plaintext", Content = "" },
                    new ProjectFile { Path = "package.json", Name = "package.json", Language = "json", Content = "{}" },
                    new ProjectFile { Path = "README.md", Name = "README.md", Language = "markdown", Content = "# Project" }
                });
                break;
            case "dotnet-blazor":
            case "dotnet":
                files.AddRange(new[]
                {
                    new ProjectFile { Path = "src/Program.cs", Name = "Program.cs", Language = "csharp", Content = "// Entry point" },
                    new ProjectFile { Path = "src/Pages/Index.razor", Name = "Index.razor", Language = "razor", Content = "@page \"/\"" },
                    new ProjectFile { Path = "src/Shared/MainLayout.razor", Name = "MainLayout.razor", Language = "razor", Content = "@inherits LayoutComponentBase" },
                    new ProjectFile { Path = "src/wwwroot/css/app.css", Name = "app.css", Language = "css", Content = "/* Styles */" },
                    new ProjectFile { Path = "README.md", Name = "README.md", Language = "markdown", Content = "# Project" }
                });
                break;
            case "python-fastapi":
            case "python":
                files.AddRange(new[]
                {
                    new ProjectFile { Path = "src/main.py", Name = "main.py", Language = "python", Content = "# FastAPI app" },
                    new ProjectFile { Path = "src/routes/__init__.py", Name = "__init__.py", Language = "python", Content = "" },
                    new ProjectFile { Path = "src/models/__init__.py", Name = "__init__.py", Language = "python", Content = "" },
                    new ProjectFile { Path = "requirements.txt", Name = "requirements.txt", Language = "plaintext", Content = "fastapi\nuvicorn" },
                    new ProjectFile { Path = "README.md", Name = "README.md", Language = "markdown", Content = "# Project" }
                });
                break;
            default: // vanilla HTML/CSS/JS
                files.AddRange(new[]
                {
                    new ProjectFile { Path = "index.html", Name = "index.html", Language = "html", Content = "<!DOCTYPE html>\n<html>\n<head>\n  <title>Project</title>\n</head>\n<body>\n</body>\n</html>" },
                    new ProjectFile { Path = "css/styles.css", Name = "styles.css", Language = "css", Content = "/* Styles */" },
                    new ProjectFile { Path = "js/main.js", Name = "main.js", Language = "javascript", Content = "// Main JS" },
                    new ProjectFile { Path = "README.md", Name = "README.md", Language = "markdown", Content = "# Project" }
                });
                break;
        }

        return files;
    }

    // Parse files from agent response using // FILE: markers and code blocks
    private static List<ProjectFile> ParseFilesFromResponse(string response)
    {
        var files = new List<ProjectFile>();
        if (string.IsNullOrEmpty(response)) return files;

        // Pattern 1: // FILE: path/to/file.ext followed by code
        var fileMarkerRegex = new System.Text.RegularExpressions.Regex(
            @"//\s*FILE:\s*([^\n]+)\n```(\w+)?\n([\s\S]*?)```",
            System.Text.RegularExpressions.RegexOptions.Multiline
        );

        foreach (System.Text.RegularExpressions.Match match in fileMarkerRegex.Matches(response))
        {
            var path = match.Groups[1].Value.Trim();
            var lang = match.Groups[2].Value;
            var content = match.Groups[3].Value.Trim();
            
            if (string.IsNullOrEmpty(lang))
            {
                lang = GetLanguageFromPath(path);
            }
            
            files.Add(new ProjectFile
            {
                Path = path,
                Name = System.IO.Path.GetFileName(path),
                Content = content,
                Language = lang,
                CreatedBy = AgentType.FrontendDev
            });
        }

        // Pattern 2: ## path/to/file or ### path/to/file followed by code block
        var headerFileRegex = new System.Text.RegularExpressions.Regex(
            @"#{2,3}\s*`?([a-zA-Z0-9_\-./]+\.[a-zA-Z]+)`?\s*\n```(\w+)?\n([\s\S]*?)```",
            System.Text.RegularExpressions.RegexOptions.Multiline
        );

        foreach (System.Text.RegularExpressions.Match match in headerFileRegex.Matches(response))
        {
            var path = match.Groups[1].Value.Trim();
            var lang = match.Groups[2].Value;
            var content = match.Groups[3].Value.Trim();
            
            if (files.Any(f => f.Path == path)) continue;
            
            if (string.IsNullOrEmpty(lang))
            {
                lang = GetLanguageFromPath(path);
            }
            
            files.Add(new ProjectFile
            {
                Path = path,
                Name = System.IO.Path.GetFileName(path),
                Content = content,
                Language = lang,
                CreatedBy = AgentType.FrontendDev
            });
        }

        // Pattern 3: Standalone code blocks with language hints
        if (files.Count == 0)
        {
            var blockRegex = new System.Text.RegularExpressions.Regex(
                @"```(\w+)\n([\s\S]*?)```",
                System.Text.RegularExpressions.RegexOptions.Multiline
            );
            
            int idx = 1;
            foreach (System.Text.RegularExpressions.Match match in blockRegex.Matches(response))
            {
                var lang = match.Groups[1].Value.ToLower();
                var content = match.Groups[2].Value.Trim();
                
                if (string.IsNullOrWhiteSpace(content) || content.Length < 30) continue;
                
                var (path, language) = lang switch
                {
                    "html" => ($"index.html", "html"),
                    "css" => ($"css/styles.css", "css"),
                    "javascript" or "js" => ($"js/main.js", "javascript"),
                    "jsx" => ($"src/App.jsx", "javascript"),
                    "tsx" => ($"src/App.tsx", "typescript"),
                    "vue" => ($"src/App.vue", "vue"),
                    "python" or "py" => ($"main.py", "python"),
                    "csharp" or "cs" => ($"Program.cs", "csharp"),
                    _ => ($"file{idx}.txt", "plaintext")
                };
                
                // Avoid duplicate paths
                if (files.Any(f => f.Path == path))
                {
                    path = $"file{idx}_{path}";
                }
                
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

    private static string GetLanguageFromPath(string path)
    {
        var ext = System.IO.Path.GetExtension(path).ToLower();
        return ext switch
        {
            ".html" or ".htm" => "html",
            ".css" => "css",
            ".js" => "javascript",
            ".jsx" => "javascript",
            ".ts" => "typescript",
            ".tsx" => "typescript",
            ".vue" => "vue",
            ".py" => "python",
            ".cs" => "csharp",
            ".json" => "json",
            ".md" => "markdown",
            _ => "plaintext"
        };
    }
}
