using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using AgentPlatform.Core.Interfaces;
using AgentPlatform.Core.Services;
using AgentPlatform.Agents;
using AgentPlatform.Shared.Models;

Console.WriteLine("===========================================");
Console.WriteLine("  AI Agent Platform - Starting Up");
Console.WriteLine("===========================================");

// Create shared repository instances BEFORE building host
var sharedTaskRepo = new InMemoryTaskRepository();
var sharedUserRepo = new InMemoryUserRepository();

// Set static reference IMMEDIATELY
InMemoryTaskRepository.SharedInstance = sharedTaskRepo;

var host = new HostBuilder()
    .ConfigureFunctionsWebApplication()
    .ConfigureServices((context, services) =>
    {
        // Claude AI Service
        var anthropicKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
        Console.WriteLine($"[STARTUP] ANTHROPIC_API_KEY: {(string.IsNullOrEmpty(anthropicKey) ? "NOT SET!" : anthropicKey.Substring(0, 15) + "...")}");
        
        if (!string.IsNullOrEmpty(anthropicKey))
        {
            services.AddSingleton<IClaudeService>(new ClaudeService(anthropicKey));
            Console.WriteLine("[STARTUP] ClaudeService registered");
        }
        else
        {
            Console.WriteLine("[STARTUP] ERROR: ANTHROPIC_API_KEY not set!");
            throw new InvalidOperationException("ANTHROPIC_API_KEY environment variable is required");
        }

        // Shared in-memory repositories for MVP
        services.AddSingleton<ITaskRepository>(sharedTaskRepo);
        services.AddSingleton<IUserRepository>(sharedUserRepo);
        
        // Services
        services.AddSingleton<IBudgetService, BudgetService>();
        services.AddSingleton<IAgentOrchestrator, AgentOrchestrator>();
        
        Console.WriteLine("[STARTUP] All services registered");
    })
    .Build();

Console.WriteLine("[STARTUP] Host built, starting...");
Console.WriteLine("===========================================");

host.Run();

// ========== IN-MEMORY REPOSITORIES (MVP) ==========

public class InMemoryTaskRepository : ITaskRepository
{
    private readonly Dictionary<string, AgentTask> _tasks = new();
    
    // Static shared instance for cross-function access
    public static InMemoryTaskRepository? SharedInstance { get; set; }

    public Task<AgentTask?> GetByIdAsync(string taskId, string userId)
    {
        _tasks.TryGetValue(taskId, out var task);
        // Allow system access or matching user
        if (task != null && userId != "system" && task.UserId != userId) return Task.FromResult<AgentTask?>(null);
        return Task.FromResult(task);
    }

    public Task<IEnumerable<AgentTask>> GetByUserIdAsync(string userId, int page = 1, int pageSize = 20)
    {
        var tasks = _tasks.Values
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize);
        return Task.FromResult(tasks);
    }

    public Task<IEnumerable<AgentTask>> GetByProjectIdAsync(string projectId)
    {
        var tasks = _tasks.Values
            .Where(t => t.ProjectId == projectId)
            .OrderByDescending(t => t.CreatedAt)
            .AsEnumerable();
        return Task.FromResult(tasks);
    }

    public Task<AgentTask> CreateAsync(AgentTask task)
    {
        _tasks[task.Id] = task;
        return Task.FromResult(task);
    }

    public Task<AgentTask> UpdateAsync(AgentTask task)
    {
        _tasks[task.Id] = task;
        return Task.FromResult(task);
    }

    public Task DeleteAsync(string taskId, string userId)
    {
        if (_tasks.TryGetValue(taskId, out var task) && task.UserId == userId)
            _tasks.Remove(taskId);
        return Task.CompletedTask;
    }

    public Task<int> GetCountByUserIdAsync(string userId)
    {
        return Task.FromResult(_tasks.Values.Count(t => t.UserId == userId));
    }
}

public class InMemoryUserRepository : IUserRepository
{
    private readonly Dictionary<string, UserProfile> _users = new();

    public Task<UserProfile?> GetByIdAsync(string userId)
    {
        if (!_users.TryGetValue(userId, out var user))
        {
            user = new UserProfile 
            { 
                Id = userId, 
                Email = $"{userId}@demo.com", 
                DisplayName = "Demo User",
                Budget = new BudgetStatus()
            };
            _users[userId] = user;
        }
        return Task.FromResult<UserProfile?>(user);
    }

    public Task<UserProfile?> GetByEmailAsync(string email)
    {
        var user = _users.Values.FirstOrDefault(u => u.Email == email);
        return Task.FromResult(user);
    }

    public Task<UserProfile> CreateAsync(UserProfile user)
    {
        _users[user.Id] = user;
        return Task.FromResult(user);
    }

    public Task<UserProfile> UpdateAsync(UserProfile user)
    {
        _users[user.Id] = user;
        return Task.FromResult(user);
    }

    public Task DeleteAsync(string userId)
    {
        _users.Remove(userId);
        return Task.CompletedTask;
    }
}
