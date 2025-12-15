namespace AgentPlatform.Agents;

using AgentPlatform.Core.Interfaces;
using AgentPlatform.Core.Services;
using AgentPlatform.Shared.Models;
using AgentPlatform.Agents.Implementations;

public class AgentOrchestrator : IAgentOrchestrator
{
    private readonly IClaudeService _claude;
    private readonly IBudgetService _budgetService;
    private readonly IFileParserService _fileParser;
    private readonly Dictionary<AgentType, BaseAgent> _agents;
    private const int MaxAgentChainLength = 10;

    public AgentOrchestrator(IClaudeService claude, IBudgetService budgetService)
    {
        Console.WriteLine("[ORCHESTRATOR] Initializing AgentOrchestrator");
        _claude = claude;
        _budgetService = budgetService;
        _fileParser = new FileParserService();
        _agents = InitializeAgents();
        Console.WriteLine($"[ORCHESTRATOR] Initialized with {_agents.Count} agents");
    }

    private Dictionary<AgentType, BaseAgent> InitializeAgents()
    {
        return new Dictionary<AgentType, BaseAgent>
        {
            { AgentType.Triage, new TriageAgent(_claude) },
            { AgentType.FrontendDev, new FrontendDevAgent(_claude) },
            { AgentType.BackendDev, new BackendDevAgent(_claude) },
            { AgentType.Architecture, new ArchitectureAgent(_claude) },
            { AgentType.SecurityAudit, new SecurityAuditAgent(_claude) },
            { AgentType.QA, new QAAgent(_claude) },
            { AgentType.SRE, new SREAgent(_claude) },
            { AgentType.Networking, new NetworkingAgent(_claude) },
            { AgentType.Debug, new DebugAgent(_claude) },
            { AgentType.Documentation, new DocumentationAgent(_claude) },
            { AgentType.ProjectManagement, new ProjectManagementAgent(_claude) }
        };
    }

    public async Task<(AgentResponse Response, List<AgentType> ProposedAgents)> ProcessTriageAsync(AgentTask task)
    {
        Console.WriteLine($"[ORCHESTRATOR] ProcessTriageAsync called for task {task.Id}");
        
        if (!await _budgetService.CanProcessTaskAsync(task.UserId, task.EstimatedCost))
        {
            Console.WriteLine("[ORCHESTRATOR] Budget limit reached");
            return (new AgentResponse
            {
                TaskId = task.Id,
                Agent = AgentType.Triage,
                Response = "Budget limit reached. Cannot process task.",
                Success = false
            }, new List<AgentType>());
        }

        Console.WriteLine("[ORCHESTRATOR] Calling triage agent...");
        var triageAgent = (TriageAgent)_agents[AgentType.Triage];
        var response = await triageAgent.ProcessAsync(task);
        Console.WriteLine($"[ORCHESTRATOR] Triage response: Success={response.Success}, Length={response.Response?.Length ?? 0}");
        
        await _budgetService.RecordSpendingAsync(task.UserId, response.Cost);
        
        var proposedAgents = triageAgent.ParseProposedAgents(response.Response);
        Console.WriteLine($"[ORCHESTRATOR] Parsed agents: [{string.Join(", ", proposedAgents)}]");
        
        if (!proposedAgents.Any())
        {
            proposedAgents = GetDefaultPipeline(task);
            Console.WriteLine($"[ORCHESTRATOR] Using default pipeline: [{string.Join(", ", proposedAgents)}]");
        }
        
        return (response, proposedAgents);
    }

    private List<AgentType> GetDefaultPipeline(AgentTask task)
    {
        var lower = (task.Title + " " + task.Description).ToLower();
        
        if (lower.Contains("ui") || lower.Contains("page") || lower.Contains("landing") || 
            lower.Contains("website") || lower.Contains("frontend") || lower.Contains("component"))
        {
            return new List<AgentType> { AgentType.FrontendDev };
        }
        
        if (lower.Contains("api") || lower.Contains("backend") || lower.Contains("server") ||
            lower.Contains("endpoint") || lower.Contains("database"))
        {
            return new List<AgentType> { AgentType.BackendDev };
        }
        
        if (lower.Contains("app") || lower.Contains("application") || lower.Contains("build") ||
            lower.Contains("create") || lower.Contains("full"))
        {
            return new List<AgentType> { AgentType.Architecture, AgentType.FrontendDev, AgentType.BackendDev };
        }
        
        return new List<AgentType> { AgentType.FrontendDev };
    }

    public async Task<AgentResponse> ProcessApprovedTaskAsync(AgentTask task, List<AgentType> approvedAgents)
    {
        if (!await _budgetService.CanProcessTaskAsync(task.UserId, task.EstimatedCost))
        {
            return new AgentResponse
            {
                TaskId = task.Id,
                Agent = AgentType.Triage,
                Response = "Budget limit reached.",
                Success = false
            };
        }

        if (await _budgetService.IsKillSwitchTriggeredAsync(task.UserId))
        {
            return new AgentResponse
            {
                TaskId = task.Id,
                Agent = AgentType.Triage,
                Response = "Kill switch triggered.",
                Success = false
            };
        }

        var responses = new List<AgentResponse>();
        var agentChain = new List<string>();
        var allFiles = new List<ProjectFile>();
        var agentOutputs = new Dictionary<string, AgentContribution>();
        var hasAnySuccess = false;

        foreach (var agentType in approvedAgents.Take(MaxAgentChainLength))
        {
            try
            {
                var contextTask = task with 
                { 
                    Description = task.Description + (responses.Count > 0 
                        ? $"\n\n[Previous agents: {string.Join(", ", agentChain)}. Files created: {allFiles.Count}]" 
                        : "")
                };
                
                var response = await RouteToAgentAsync(contextTask, agentType);
                responses.Add(response);
                agentChain.Add(agentType.ToString());

                await _budgetService.RecordSpendingAsync(task.UserId, response.Cost);

                // Parse files from agent response
                var parsedFiles = _fileParser.ParseFilesFromResponse(response.Response, agentType);
                
                // Add to collection (merge if file already exists)
                foreach (var file in parsedFiles)
                {
                    var existing = allFiles.FindIndex(f => f.Path == file.Path);
                    if (existing >= 0)
                    {
                        allFiles[existing] = file with { LastModifiedBy = agentType };
                    }
                    else
                    {
                        allFiles.Add(file);
                    }
                }

                // Track agent contribution
                agentOutputs[agentType.ToString()] = new AgentContribution
                {
                    Agent = agentType,
                    Summary = GetSummary(response.Response),
                    FullResponse = response.Response,
                    FilesCreated = parsedFiles.Select(f => f.Path).ToList(),
                    Cost = response.Cost,
                    Timestamp = DateTime.UtcNow,
                    Success = response.Success,
                    Error = response.Success ? null : response.Response
                };

                if (response.Success)
                {
                    hasAnySuccess = true;
                }
            }
            catch (Exception ex)
            {
                responses.Add(new AgentResponse
                {
                    TaskId = task.Id,
                    Agent = agentType,
                    Response = $"[Agent {agentType} error: {ex.Message}]",
                    Success = false,
                    Cost = 0
                });
                agentChain.Add($"{agentType}(error)");
                
                agentOutputs[agentType.ToString()] = new AgentContribution
                {
                    Agent = agentType,
                    Summary = "Error occurred",
                    FullResponse = ex.Message,
                    Success = false,
                    Error = ex.Message,
                    Timestamp = DateTime.UtcNow
                };
            }
        }

        // Build comprehensive response with file structure
        var totalCost = responses.Sum(r => r.Cost);
        var finalResponse = BuildFinalResponse(responses, allFiles, agentOutputs);

        return new AgentResponse
        {
            TaskId = task.Id,
            Agent = responses.LastOrDefault(r => r.Success)?.Agent ?? AgentType.Triage,
            Response = finalResponse,
            Success = hasAnySuccess,
            Cost = totalCost,
            Timestamp = DateTime.UtcNow,
            Metadata = new Dictionary<string, object>
            {
                ["agentChain"] = agentChain,
                ["totalResponses"] = responses.Count,
                ["successfulResponses"] = responses.Count(r => r.Success),
                ["totalCost"] = totalCost,
                ["files"] = allFiles.Select(f => new { f.Path, f.Language, CreatedBy = f.CreatedBy.ToString() }).ToList(),
                ["fileCount"] = allFiles.Count,
                ["agentOutputs"] = agentOutputs
            }
        };
    }

    private string GetSummary(string response)
    {
        var lines = response.Split('\n').Where(l => !string.IsNullOrWhiteSpace(l) && !l.StartsWith("```") && !l.StartsWith("//")).Take(3);
        var summary = string.Join(" ", lines);
        return summary.Length > 200 ? summary.Substring(0, 200) + "..." : summary;
    }

    private string BuildFinalResponse(List<AgentResponse> responses, List<ProjectFile> files, Dictionary<string, AgentContribution> outputs)
    {
        var sb = new System.Text.StringBuilder();
        
        sb.AppendLine("# 🏗️ Project Build Complete\n");
        
        // File structure summary
        sb.AppendLine($"## 📁 Files Created ({files.Count} total)\n");
        
        var grouped = files.GroupBy(f => 
        {
            var dir = System.IO.Path.GetDirectoryName(f.Path)?.Replace('\\', '/') ?? "";
            return string.IsNullOrEmpty(dir) ? "root" : dir;
        });
        
        foreach (var group in grouped.OrderBy(g => g.Key))
        {
            sb.AppendLine($"### 📂 {group.Key}/");
            foreach (var file in group.OrderBy(f => f.Name))
            {
                sb.AppendLine($"- 📄 `{file.Name}` _{file.Language}_ (by {file.CreatedBy})");
            }
            sb.AppendLine();
        }

        // Agent summary
        sb.AppendLine("## 🤖 Agent Contributions\n");
        foreach (var output in outputs.Values.OrderBy(o => o.Timestamp))
        {
            var icon = output.Success ? "✅" : "❌";
            sb.AppendLine($"### {icon} {output.Agent}");
            sb.AppendLine($"- Files: {output.FilesCreated.Count}");
            sb.AppendLine($"- Cost: ${output.Cost:F4}");
            if (!string.IsNullOrEmpty(output.Error))
                sb.AppendLine($"- Error: {output.Error}");
            sb.AppendLine();
        }

        // Full file contents
        sb.AppendLine("\n---\n\n# 📝 File Contents\n");
        foreach (var file in files.OrderBy(f => f.Path))
        {
            sb.AppendLine($"## 📄 {file.Path}");
            sb.AppendLine($"_Created by {file.CreatedBy}_\n");
            sb.AppendLine($"```{file.Language}");
            sb.AppendLine(file.Content);
            sb.AppendLine("```\n");
        }

        return sb.ToString();
    }

    public async Task<AgentResponse> ProcessTaskAsync(AgentTask task)
    {
        var (triageResponse, proposedAgents) = await ProcessTriageAsync(task);
        
        if (!triageResponse.Success || !proposedAgents.Any())
            return triageResponse;

        return await ProcessApprovedTaskAsync(task, proposedAgents);
    }

    public async Task<AgentResponse> RouteToAgentAsync(AgentTask task, AgentType agent)
    {
        if (!_agents.TryGetValue(agent, out var agentInstance))
        {
            return new AgentResponse
            {
                TaskId = task.Id,
                Agent = agent,
                Response = $"Agent {agent} not found",
                Success = false
            };
        }

        return await agentInstance.ProcessAsync(task);
    }
}
