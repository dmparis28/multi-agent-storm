namespace AgentPlatform.Shared.Models;

// Project - contains multiple tasks and a unified file structure
public record Project
{
    public string Id { get; init; } = Guid.NewGuid().ToString();
    public string UserId { get; init; } = "default-user";
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string TechStack { get; init; } = "vanilla"; // react, vue, nextjs, dotnet, etc.
    public ProjectStatus Status { get; init; } = ProjectStatus.Active;
    public List<string> TaskIds { get; init; } = new();
    public List<ProjectFile> Files { get; init; } = new();
    public Dictionary<AgentType, AgentContribution> AgentContributions { get; init; } = new();
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; init; } = DateTime.UtcNow;
}

public enum ProjectStatus
{
    Active,
    Completed,
    Archived
}

public record ProjectFile
{
    public string Id { get; init; } = Guid.NewGuid().ToString();
    public string Path { get; init; } = string.Empty; // e.g., "src/components/Header.tsx"
    public string Name { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public string Language { get; init; } = "plaintext"; // html, css, javascript, typescript, csharp, etc.
    public AgentType CreatedBy { get; init; }
    public AgentType LastModifiedBy { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; init; } = DateTime.UtcNow;
}

public record AgentContribution
{
    public AgentType Agent { get; init; }
    public string Summary { get; init; } = string.Empty;
    public string FullResponse { get; init; } = string.Empty;
    public List<string> FilesCreated { get; init; } = new();
    public List<string> FilesModified { get; init; } = new();
    public decimal Cost { get; init; }
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
    public bool Success { get; init; }
    public string? Error { get; init; }
}

public enum AgentType
{
    Triage,
    FrontendDev,
    BackendDev,
    Architecture,
    SecurityAudit,
    QA,
    SRE,
    Networking,
    Debug,
    Documentation,
    ProjectManagement
}

public enum TaskStatus
{
    Pending,
    Queued,
    InProgress,
    AwaitingApproval,
    Approved,
    Completed,
    Failed,
    Cancelled
}

// Progress tracking for real-time updates
public record TaskProgress
{
    public int Percentage { get; init; } = 0;
    public string Stage { get; init; } = "Initializing";
    public string Message { get; init; } = "";
    public string? CurrentAgent { get; init; }
    public int CompletedAgents { get; init; } = 0;
    public int TotalAgents { get; init; } = 0;
    public List<string> CompletedSteps { get; init; } = new();
}

public enum TaskPriority
{
    Low,
    Medium,
    High,
    Critical
}

public record AgentTask
{
    public string Id { get; init; } = Guid.NewGuid().ToString();
    public string UserId { get; init; } = string.Empty;
    public string? ProjectId { get; init; }  // Link to parent project
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string? TechStack { get; init; }  // Tech stack for this task
    public AgentType AssignedAgent { get; init; }
    public TaskStatus Status { get; init; } = TaskStatus.Pending;
    public TaskPriority Priority { get; init; } = TaskPriority.Medium;
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime? StartedAt { get; init; }
    public DateTime? CompletedAt { get; init; }
    public string? TriagePlan { get; init; }
    public List<AgentType> ProposedAgents { get; init; } = new();
    public string? Result { get; init; }
    public string? Error { get; init; }
    public decimal EstimatedCost { get; init; }
    public decimal ActualCost { get; init; }
    public List<string> AgentChain { get; init; } = new();
    public List<TaskAttachment> Attachments { get; init; } = new();
    public Dictionary<AgentType, AgentContribution> AgentOutputs { get; init; } = new();  // Individual agent outputs
    public TaskProgress Progress { get; init; } = new();  // Real-time progress tracking
}

public record TaskAttachment
{
    public string FileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
}

// Skills & Frameworks System
public record AgentSkill
{
    public string Id { get; init; } = Guid.NewGuid().ToString();
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public SkillCategory Category { get; init; }
    public List<string> Technologies { get; init; } = new();
    public string PromptTemplate { get; init; } = string.Empty;
    public string ExampleCode { get; init; } = string.Empty;
    public bool IsBuiltIn { get; init; } = false;
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
}

public enum SkillCategory
{
    Frontend,
    Backend,
    Database,
    Cloud,
    Mobile,
    DevOps,
    Testing,
    Security,
    AI_ML,
    Other
}

public record TechStack
{
    public string Id { get; init; } = Guid.NewGuid().ToString();
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public List<string> FrontendTech { get; init; } = new();
    public List<string> BackendTech { get; init; } = new();
    public List<string> DatabaseTech { get; init; } = new();
    public List<string> CloudTech { get; init; } = new();
    public string PromptContext { get; init; } = string.Empty;
    public bool IsDefault { get; init; } = false;
}

public record AgentResponse
{
    public string TaskId { get; init; } = string.Empty;
    public AgentType Agent { get; init; }
    public string Response { get; init; } = string.Empty;
    public bool Success { get; init; }
    public decimal TokensUsed { get; init; }
    public decimal Cost { get; init; }
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
    public AgentType? NextAgent { get; init; }
    public Dictionary<string, object> Metadata { get; init; } = new();
}

public record BudgetStatus
{
    public decimal DailyLimit { get; init; } = 25m;
    public decimal MonthlyLimit { get; init; } = 650m;
    public decimal HourlyKillSwitch { get; init; } = 20m;
    public decimal DailySpent { get; init; }
    public decimal MonthlySpent { get; init; }
    public decimal HourlySpent { get; init; }
    public bool IsKillSwitchTriggered { get; init; }
    public DateTime LastUpdated { get; init; } = DateTime.UtcNow;
}

public record UserProfile
{
    public string Id { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public BudgetStatus Budget { get; init; } = new();
}
