namespace AgentPlatform.Functions.Api;

using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using AgentPlatform.Core.Services;

public class HealthFunctions
{
    private readonly ILogger<HealthFunctions> _logger;
    private readonly IClaudeService _claudeService;

    public HealthFunctions(ILogger<HealthFunctions> logger, IClaudeService claudeService)
    {
        _logger = logger;
        _claudeService = claudeService;
    }

    [Function("Health")]
    public async Task<HttpResponseData> Health(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "health")] HttpRequestData req)
    {
        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new HealthResponse
        {
            Status = "Healthy",
            Timestamp = DateTime.UtcNow,
            Version = "1.0.0-mvp"
        });
        return response;
    }

    [Function("TestClaude")]
    public async Task<HttpResponseData> TestClaude(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "test-claude")] HttpRequestData req)
    {
        Console.WriteLine("[TEST] TestClaude endpoint called");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        
        try
        {
            Console.WriteLine("[TEST] Calling Claude API...");
            var result = await _claudeService.SendMessageAsync(
                "You are a helpful assistant. Respond briefly.",
                "Say 'Hello, the API is working!' and nothing else."
            );
            sw.Stop();
            
            Console.WriteLine($"[TEST] Claude responded in {sw.ElapsedMilliseconds}ms: {result}");
            
            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(new 
            { 
                success = true, 
                message = result,
                responseTimeMs = sw.ElapsedMilliseconds
            });
            return response;
        }
        catch (Exception ex)
        {
            sw.Stop();
            Console.WriteLine($"[TEST] Claude FAILED: {ex.Message}");
            Console.WriteLine($"[TEST] Stack: {ex.StackTrace}");
            
            var response = req.CreateResponse(HttpStatusCode.InternalServerError);
            await response.WriteAsJsonAsync(new 
            { 
                success = false, 
                error = ex.Message,
                stack = ex.StackTrace,
                responseTimeMs = sw.ElapsedMilliseconds
            });
            return response;
        }
    }

    [Function("HealthDetailed")]
    public async Task<HttpResponseData> HealthDetailed(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "health/detailed")] HttpRequestData req)
    {
        var checks = new List<HealthCheck>();

        // Check Claude API
        var anthropicKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
        checks.Add(new HealthCheck
        {
            Name = "Claude API",
            Status = !string.IsNullOrEmpty(anthropicKey) ? "Configured" : "NotConfigured"
        });

        // In-memory storage always healthy
        checks.Add(new HealthCheck
        {
            Name = "Storage",
            Status = "Healthy (In-Memory)"
        });

        var overallStatus = checks.All(c => c.Status.Contains("Healthy") || c.Status == "Configured") 
            ? "Healthy" 
            : "Degraded";

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new DetailedHealthResponse
        {
            Status = overallStatus,
            Timestamp = DateTime.UtcNow,
            Version = "1.0.0-mvp",
            Checks = checks
        });
        return response;
    }

    [Function("Ready")]
    public HttpResponseData Ready(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "ready")] HttpRequestData req)
    {
        var response = req.CreateResponse(HttpStatusCode.OK);
        response.WriteString("Ready");
        return response;
    }

    [Function("Live")]
    public HttpResponseData Live(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "live")] HttpRequestData req)
    {
        var response = req.CreateResponse(HttpStatusCode.OK);
        response.WriteString("Alive");
        return response;
    }
}

public record HealthResponse
{
    public string Status { get; init; } = string.Empty;
    public DateTime Timestamp { get; init; }
    public string Version { get; init; } = string.Empty;
}

public record DetailedHealthResponse : HealthResponse
{
    public List<HealthCheck> Checks { get; init; } = new();
}

public record HealthCheck
{
    public string Name { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public long ResponseTime { get; init; }
    public string? Error { get; init; }
}
