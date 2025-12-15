namespace AgentPlatform.Core.Interfaces;

using AgentPlatform.Shared.Models;
using AgentPlatform.Shared.DTOs;

public interface ITaskRepository
{
    Task<AgentTask?> GetByIdAsync(string id, string userId);
    Task<IEnumerable<AgentTask>> GetByUserIdAsync(string userId, int page = 1, int pageSize = 20);
    Task<IEnumerable<AgentTask>> GetByProjectIdAsync(string projectId);
    Task<AgentTask> CreateAsync(AgentTask task);
    Task<AgentTask> UpdateAsync(AgentTask task);
    Task DeleteAsync(string id, string userId);
    Task<int> GetCountByUserIdAsync(string userId);
}

public interface IUserRepository
{
    Task<UserProfile?> GetByIdAsync(string id);
    Task<UserProfile?> GetByEmailAsync(string email);
    Task<UserProfile> CreateAsync(UserProfile user);
    Task<UserProfile> UpdateAsync(UserProfile user);
    Task DeleteAsync(string id);
}

public interface IBudgetService
{
    Task<BudgetStatus> GetBudgetStatusAsync(string userId);
    Task<bool> CanProcessTaskAsync(string userId, decimal estimatedCost);
    Task RecordSpendingAsync(string userId, decimal amount);
    Task<bool> IsKillSwitchTriggeredAsync(string userId);
    Task ResetDailyBudgetAsync(string userId);
    Task ResetMonthlyBudgetAsync(string userId);
}

public interface ITaskService
{
    Task<TaskResponse> CreateTaskAsync(string userId, CreateTaskRequest request);
    Task<TaskResponse?> GetTaskAsync(string userId, string taskId);
    Task<TaskListResponse> GetTasksAsync(string userId, int page = 1, int pageSize = 20);
    Task<TaskResponse> CancelTaskAsync(string userId, string taskId);
}

public interface IAgentOrchestrator
{
    Task<AgentResponse> ProcessTaskAsync(AgentTask task);
    Task<(AgentResponse Response, List<AgentType> ProposedAgents)> ProcessTriageAsync(AgentTask task);
    Task<AgentResponse> ProcessApprovedTaskAsync(AgentTask task, List<AgentType> approvedAgents);
    Task<AgentResponse> RouteToAgentAsync(AgentTask task, AgentType agent);
}
