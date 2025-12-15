namespace AgentPlatform.Web.Services;

using System.Net.Http.Json;
using AgentPlatform.Shared.Models;
using AgentPlatform.Shared.DTOs;

public interface ITaskService
{
    Task<TaskResponse?> CreateTaskAsync(CreateTaskRequest request);
    Task<TaskResponse?> GetTaskAsync(string taskId);
    Task<TaskListResponse?> GetTasksAsync(int page = 1, int pageSize = 20);
    Task<TaskResponse?> CancelTaskAsync(string taskId);
    Task<TaskResponse?> ApproveTaskAsync(string taskId, List<AgentType>? selectedAgents = null);
    Task<TaskResponse?> RejectTaskAsync(string taskId);
}

public interface IProjectService
{
    Task<List<ProjectListResponse>> GetProjectsAsync();
    Task<ProjectResponse?> GetProjectAsync(string projectId);
    Task<ProjectListResponse?> CreateProjectAsync(CreateProjectRequest request);
    Task DeleteProjectAsync(string projectId);
}

public interface IBudgetService
{
    Task<BudgetResponse?> GetBudgetAsync();
    Task<bool> IsKillSwitchTriggeredAsync();
}

public interface IAuthService
{
    Task<AgentPlatform.Shared.Models.UserProfile?> GetCurrentUserAsync();
    Task LoginAsync();
    Task LogoutAsync();
}

public class ProjectService : IProjectService
{
    private readonly HttpClient _http;

    public ProjectService(HttpClient http)
    {
        _http = http;
        Console.WriteLine($"ProjectService created with BaseAddress: {_http.BaseAddress}");
    }

    public async Task<List<ProjectListResponse>> GetProjectsAsync()
    {
        try
        {
            Console.WriteLine($"GetProjects: calling {_http.BaseAddress}projects");
            var result = await _http.GetFromJsonAsync<List<ProjectListResponse>>("projects");
            Console.WriteLine($"GetProjects returned {result?.Count ?? 0} projects");
            return result ?? new();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"GetProjects exception: {ex.GetType().Name} - {ex.Message}");
            return new();
        }
    }

    public async Task<ProjectResponse?> GetProjectAsync(string projectId)
    {
        try
        {
            Console.WriteLine($"GetProject: calling projects/{projectId}");
            return await _http.GetFromJsonAsync<ProjectResponse>($"projects/{projectId}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"GetProject exception: {ex.Message}");
            return null;
        }
    }

    public async Task<ProjectListResponse?> CreateProjectAsync(CreateProjectRequest request)
    {
        try
        {
            Console.WriteLine($"CreateProjectAsync: Name={request.Name}, Stack={request.TechStack}");
            Console.WriteLine($"POST to: {_http.BaseAddress}projects");
            
            var response = await _http.PostAsJsonAsync("projects", request);
            Console.WriteLine($"Response status: {response.StatusCode}");
            
            var content = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"Response content: {content}");
            
            if (response.IsSuccessStatusCode)
            {
                var result = System.Text.Json.JsonSerializer.Deserialize<ProjectListResponse>(content, 
                    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                Console.WriteLine($"Deserialized result: Id={result?.Id}");
                return result;
            }
            
            Console.WriteLine($"CreateProject failed with {response.StatusCode}: {content}");
            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"CreateProjectAsync exception: {ex.GetType().Name} - {ex.Message}");
            return null;
        }
    }

    public async Task DeleteProjectAsync(string projectId)
    {
        try
        {
            var response = await _http.DeleteAsync($"projects/{projectId}");
            Console.WriteLine($"DeleteProject response: {response.StatusCode}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"DeleteProject exception: {ex.Message}");
        }
    }
}

public class TaskService : ITaskService
{
    private readonly HttpClient _http;

    public TaskService(HttpClient http)
    {
        _http = http;
    }

    public async Task<TaskResponse?> CreateTaskAsync(CreateTaskRequest request)
    {
        try
        {
            var response = await _http.PostAsJsonAsync("tasks", request);
            var content = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"CreateTask response: {response.StatusCode} - {content}");
            
            if (response.IsSuccessStatusCode)
                return await response.Content.ReadFromJsonAsync<TaskResponse>();
            
            Console.WriteLine($"CreateTask failed: {content}");
            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"CreateTask exception: {ex.Message}");
            throw;
        }
    }

    public async Task<TaskResponse?> GetTaskAsync(string taskId)
    {
        try
        {
            return await _http.GetFromJsonAsync<TaskResponse>($"tasks/{taskId}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"GetTask exception: {ex.Message}");
            return null;
        }
    }

    public async Task<TaskListResponse?> GetTasksAsync(int page = 1, int pageSize = 20)
    {
        try
        {
            return await _http.GetFromJsonAsync<TaskListResponse>($"tasks?page={page}&pageSize={pageSize}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"GetTasks exception: {ex.Message}");
            return new TaskListResponse { Tasks = new(), TotalCount = 0, Page = page, PageSize = pageSize };
        }
    }

    public async Task<TaskResponse?> CancelTaskAsync(string taskId)
    {
        var response = await _http.PostAsync($"tasks/{taskId}/cancel", null);
        if (response.IsSuccessStatusCode)
            return await response.Content.ReadFromJsonAsync<TaskResponse>();
        return null;
    }

    public async Task<TaskResponse?> ApproveTaskAsync(string taskId, List<AgentType>? selectedAgents = null)
    {
        try
        {
            Console.WriteLine($"[APPROVE] Starting approval for task {taskId}");
            HttpResponseMessage response;
            if (selectedAgents?.Any() == true)
            {
                var content = JsonContent.Create(new { SelectedAgents = selectedAgents });
                response = await _http.PostAsync($"tasks/{taskId}/approve", content);
            }
            else
            {
                response = await _http.PostAsync($"tasks/{taskId}/approve", null);
            }
            
            Console.WriteLine($"[APPROVE] Response status: {response.StatusCode}");
            var responseBody = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"[APPROVE] Response length: {responseBody.Length}");
            Console.WriteLine($"[APPROVE] Response preview: {(responseBody.Length > 500 ? responseBody.Substring(0, 500) + "..." : responseBody)}");
            
            if (response.IsSuccessStatusCode)
            {
                var result = System.Text.Json.JsonSerializer.Deserialize<TaskResponse>(responseBody, 
                    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                Console.WriteLine($"[APPROVE] Deserialized - Status: {result?.Status}, Result length: {result?.Result?.Length ?? 0}");
                return result;
            }
            
            Console.WriteLine($"ApproveTask failed: {responseBody}");
            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"ApproveTask exception: {ex.Message}");
            return null;
        }
    }

    public async Task<TaskResponse?> RejectTaskAsync(string taskId)
    {
        var response = await _http.PostAsync($"tasks/{taskId}/reject", null);
        if (response.IsSuccessStatusCode)
            return await response.Content.ReadFromJsonAsync<TaskResponse>();
        return null;
    }
}

public class BudgetService : IBudgetService
{
    private readonly HttpClient _http;

    public BudgetService(HttpClient http)
    {
        _http = http;
    }

    public async Task<BudgetResponse?> GetBudgetAsync()
    {
        return await _http.GetFromJsonAsync<BudgetResponse>("budget");
    }

    public async Task<bool> IsKillSwitchTriggeredAsync()
    {
        var result = await _http.GetFromJsonAsync<KillSwitchResponse>("budget/killswitch");
        return result?.IsTriggered ?? false;
    }

    private record KillSwitchResponse(bool IsTriggered);
}

// AuthService implementation is in Program.cs (MockAuthService)
