namespace AgentPlatform.Shared.DTOs;

using AgentPlatform.Shared.Models;

// Project DTOs
public record CreateProjectRequest
{
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string TechStack { get; init; } = "vanilla";
}

public record ProjectResponse
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string TechStack { get; init; } = string.Empty;
    public ProjectStatus Status { get; init; }
    public List<TaskResponse> Tasks { get; init; } = new();
    public List<ProjectFileResponse> Files { get; init; } = new();
    public Dictionary<string, AgentContributionResponse> AgentContributions { get; init; } = new();
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

public record ProjectFileResponse
{
    public string Id { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public string Language { get; init; } = string.Empty;
    public string CreatedBy { get; init; } = string.Empty;
    public DateTime UpdatedAt { get; init; }
}

public record AgentContributionResponse
{
    public string Agent { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public string FullResponse { get; init; } = string.Empty;
    public List<string> FilesCreated { get; init; } = new();
    public List<string> FilesModified { get; init; } = new();
    public decimal Cost { get; init; }
    public DateTime Timestamp { get; init; }
    public bool Success { get; init; }
    public string? Error { get; init; }
}

public record ProjectListResponse
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string TechStack { get; init; } = string.Empty;
    public ProjectStatus Status { get; init; }
    public int TaskCount { get; init; }
    public int FileCount { get; init; }
    public DateTime UpdatedAt { get; init; }
}

// Task DTOs

public record CreateTaskRequest
{
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public TaskPriority Priority { get; init; } = TaskPriority.Medium;
    public List<FileAttachment> Attachments { get; init; } = new();
    public string? TechStack { get; init; }
    public string? ProjectId { get; init; }  // Link task to a project
}

public record FileAttachment
{
    public string FileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = string.Empty;
    public string Base64Content { get; init; } = string.Empty;
}

public record TaskResponse
{
    public string Id { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public AgentType AssignedAgent { get; init; }
    public TaskStatus Status { get; init; }
    public TaskPriority Priority { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? CompletedAt { get; init; }
    public string? TriagePlan { get; init; }
    public List<AgentType> ProposedAgents { get; init; } = new();
    public string? Result { get; init; }
    public decimal Cost { get; init; }
    public string? TechStack { get; init; }
    public Dictionary<string, string>? AgentOutputs { get; init; }
    public TaskProgressResponse Progress { get; init; } = new();
    public string? ProjectId { get; init; }
    public int FileCount { get; init; }
    public List<FileInfo>? Files { get; init; }
}

public record FileInfo
{
    public string Path { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Language { get; init; } = string.Empty;
}

public record TaskProgressResponse
{
    public int Percentage { get; init; } = 0;
    public string Stage { get; init; } = "Initializing";
    public string Message { get; init; } = "";
    public string? CurrentAgent { get; init; }
    public int CompletedAgents { get; init; } = 0;
    public int TotalAgents { get; init; } = 0;
    public List<string> CompletedSteps { get; init; } = new();
}

public record TaskListResponse
{
    public List<TaskResponse> Tasks { get; init; } = new();
    public int TotalCount { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
}

public record BudgetResponse
{
    public decimal DailyLimit { get; init; }
    public decimal MonthlyLimit { get; init; }
    public decimal DailySpent { get; init; }
    public decimal MonthlySpent { get; init; }
    public decimal DailyRemaining { get; init; }
    public decimal MonthlyRemaining { get; init; }
    public bool IsLimited { get; init; }
    public decimal HourlyRate { get; init; }
    public decimal KillSwitchLimit { get; init; } = 20;
}

public record AuthResponse
{
    public string AccessToken { get; init; } = string.Empty;
    public string RefreshToken { get; init; } = string.Empty;
    public int ExpiresIn { get; init; }
    public UserProfile User { get; init; } = new();
}

public record ApiError
{
    public string Code { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public Dictionary<string, string[]>? ValidationErrors { get; init; }
}

// Skills DTOs
public record CreateSkillRequest
{
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public SkillCategory Category { get; init; }
    public List<string> Technologies { get; init; } = new();
    public string PromptTemplate { get; init; } = string.Empty;
    public string ExampleCode { get; init; } = string.Empty;
}

public record SkillResponse
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public SkillCategory Category { get; init; }
    public List<string> Technologies { get; init; } = new();
    public bool IsBuiltIn { get; init; }
}

public record TechStackResponse
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public List<string> FrontendTech { get; init; } = new();
    public List<string> BackendTech { get; init; } = new();
    public List<string> DatabaseTech { get; init; } = new();
    public List<string> CloudTech { get; init; } = new();
    public bool IsDefault { get; init; }
}
