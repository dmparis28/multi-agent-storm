namespace AgentPlatform.Agents;

using AgentPlatform.Core.Services;
using AgentPlatform.Shared.Models;

public abstract class BaseAgent
{
    protected readonly IClaudeService _claude;
    public abstract AgentType Type { get; }
    public abstract string SystemPrompt { get; }

    protected BaseAgent(IClaudeService claude)
    {
        _claude = claude;
    }

    public virtual async Task<AgentResponse> ProcessAsync(AgentTask task)
    {
        Console.WriteLine($"[AGENT:{Type}] ProcessAsync started for task {task.Id}");
        var startTime = DateTime.UtcNow;

        try
        {
            Console.WriteLine($"[AGENT:{Type}] Executing...");
            var result = await ExecuteAsync(task);
            Console.WriteLine($"[AGENT:{Type}] Execution complete, result length: {result?.Length ?? 0}");
            
            var nextAgent = DetermineNextAgent(task, result);
            var processingTime = (DateTime.UtcNow - startTime).TotalMilliseconds;

            // Estimate cost: ~$0.003 per 1K input tokens, ~$0.015 per 1K output tokens
            var estimatedCost = 0.01m; // rough estimate per call

            return new AgentResponse
            {
                TaskId = task.Id,
                Agent = Type,
                Response = result,
                Success = true,
                NextAgent = nextAgent,
                Cost = estimatedCost,
                Timestamp = DateTime.UtcNow,
                Metadata = new Dictionary<string, object>
                {
                    ["processingTime"] = processingTime,
                    ["model"] = "claude-sonnet-4-20250514"
                }
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AGENT:{Type}] ERROR: {ex.Message}");
            return new AgentResponse
            {
                TaskId = task.Id,
                Agent = Type,
                Response = $"Error: {ex.Message}",
                Success = false,
                Timestamp = DateTime.UtcNow
            };
        }
    }

    protected virtual async Task<string> ExecuteAsync(AgentTask task)
    {
        var userMessage = $"Task: {task.Title}\n\nDescription: {task.Description}\n\nPriority: {task.Priority}";
        
        // Include file attachments info
        if (task.Attachments.Any())
        {
            userMessage += "\n\n--- Attached Files ---";
            foreach (var attachment in task.Attachments)
            {
                userMessage += $"\n\nFile: {attachment.FileName} ({attachment.ContentType})";
                
                // For text files, include content directly
                if (attachment.ContentType.StartsWith("text/") || 
                    attachment.ContentType.Contains("json") ||
                    attachment.ContentType.Contains("xml") ||
                    attachment.ContentType.Contains("javascript") ||
                    attachment.ContentType.Contains("typescript"))
                {
                    try
                    {
                        var content = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(attachment.Content));
                        userMessage += $"\nContent:\n```\n{content}\n```";
                    }
                    catch
                    {
                        userMessage += "\n[Binary content - cannot display]";
                    }
                }
                else
                {
                    userMessage += "\n[Binary file attached]";
                }
            }
        }
        
        Console.WriteLine($"[AGENT:{Type}] Calling Claude with {userMessage.Length} chars");
        return await _claude.SendMessageAsync(SystemPrompt, userMessage);
    }

    protected abstract AgentType? DetermineNextAgent(AgentTask task, string result);
}
