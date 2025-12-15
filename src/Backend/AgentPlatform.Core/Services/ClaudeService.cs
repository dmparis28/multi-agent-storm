namespace AgentPlatform.Core.Services;

using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

public interface IClaudeService
{
    Task<string> SendMessageAsync(string systemPrompt, string userMessage);
}

public class ClaudeService : IClaudeService
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private const string ApiUrl = "https://api.anthropic.com/v1/messages";
    private const string Model = "claude-sonnet-4-20250514";
    private const int MaxRetries = 4;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(180);

    public ClaudeService(string apiKey)
    {
        Console.WriteLine($"[CLAUDE] Initializing ClaudeService with API key: {(string.IsNullOrEmpty(apiKey) ? "MISSING" : apiKey.Substring(0, 10) + "...")}");
        _apiKey = apiKey;
        _httpClient = new HttpClient { Timeout = Timeout };
        _httpClient.DefaultRequestHeaders.Add("x-api-key", _apiKey);
        _httpClient.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");
    }

    public async Task<string> SendMessageAsync(string systemPrompt, string userMessage)
    {
        Console.WriteLine($"[CLAUDE] SendMessageAsync called. System prompt length: {systemPrompt?.Length ?? 0}, User message length: {userMessage?.Length ?? 0}");
        
        var request = new ClaudeRequest
        {
            Model = Model,
            MaxTokens = 8192,
            System = systemPrompt,
            Messages = new[]
            {
                new ClaudeMessage { Role = "user", Content = userMessage }
            }
        };

        var json = JsonSerializer.Serialize(request, new JsonSerializerOptions 
        { 
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        });

        Console.WriteLine($"[CLAUDE] Request JSON length: {json.Length}");

        Exception? lastException = null;
        
        for (int attempt = 0; attempt <= MaxRetries; attempt++)
        {
            try
            {
                if (attempt > 0)
                {
                    Console.WriteLine($"[CLAUDE] Retry attempt {attempt}");
                    await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)));
                }

                Console.WriteLine($"[CLAUDE] Sending request to {ApiUrl} (attempt {attempt + 1})");
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                
                using var cts = new CancellationTokenSource(Timeout);
                var response = await _httpClient.PostAsync(ApiUrl, content, cts.Token);
                
                Console.WriteLine($"[CLAUDE] Response status: {response.StatusCode}");

                if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                {
                    Console.WriteLine("[CLAUDE] Rate limited (429) - waiting 5s");
                    await Task.Delay(TimeSpan.FromSeconds(5));
                    continue;
                }

                // Handle 529 Overloaded
                if ((int)response.StatusCode == 529)
                {
                    var waitTime = 10 + (attempt * 5); // 10s, 15s, 20s, 25s
                    Console.WriteLine($"[CLAUDE] API overloaded (529) - waiting {waitTime}s before retry");
                    await Task.Delay(TimeSpan.FromSeconds(waitTime));
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    var error = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"[CLAUDE] Error response: {error}");
                    throw new Exception($"Claude API error: {response.StatusCode} - {error}");
                }

                var result = await response.Content.ReadFromJsonAsync<ClaudeResponse>(new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
                });

                var responseText = result?.Content?.FirstOrDefault()?.Text ?? "No response from Claude";
                Console.WriteLine($"[CLAUDE] Success! Response length: {responseText.Length}");
                return responseText;
            }
            catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException || ex.CancellationToken.IsCancellationRequested)
            {
                Console.WriteLine($"[CLAUDE] Timeout on attempt {attempt + 1}");
                lastException = new Exception($"Request timed out after {Timeout.TotalSeconds}s (attempt {attempt + 1}/{MaxRetries + 1})");
            }
            catch (HttpRequestException ex)
            {
                Console.WriteLine($"[CLAUDE] HttpRequestException: {ex.Message}");
                lastException = ex;
            }
            catch (Exception ex) when (attempt < MaxRetries)
            {
                Console.WriteLine($"[CLAUDE] Exception on attempt {attempt + 1}: {ex.Message}");
                lastException = ex;
            }
        }

        Console.WriteLine($"[CLAUDE] All retries failed: {lastException?.Message}");
        throw lastException ?? new Exception("Failed to get response from Claude after retries");
    }
}

public class ClaudeRequest
{
    public string Model { get; set; } = "";
    public int MaxTokens { get; set; }
    public string? System { get; set; }
    public ClaudeMessage[] Messages { get; set; } = Array.Empty<ClaudeMessage>();
}

public class ClaudeMessage
{
    public string Role { get; set; } = "";
    public string Content { get; set; } = "";
}

public class ClaudeResponse
{
    public string Id { get; set; } = "";
    public string Type { get; set; } = "";
    public string Role { get; set; } = "";
    public ClaudeContent[] Content { get; set; } = Array.Empty<ClaudeContent>();
    public string Model { get; set; } = "";
    public string StopReason { get; set; } = "";
    public ClaudeUsage? Usage { get; set; }
}

public class ClaudeContent
{
    public string Type { get; set; } = "";
    public string Text { get; set; } = "";
}

public class ClaudeUsage
{
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
}
