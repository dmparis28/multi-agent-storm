using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor.Services;
using AgentPlatform.Web;
using AgentPlatform.Web.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Configure HttpClient with user header and extended timeout
var apiBaseUrl = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:7071/api/";
if (!apiBaseUrl.EndsWith("/")) apiBaseUrl += "/";
builder.Services.AddScoped(sp => 
{
    var client = new HttpClient 
    { 
        BaseAddress = new Uri(apiBaseUrl),
        Timeout = TimeSpan.FromMinutes(5) // Extended timeout for AI operations
    };
    client.DefaultRequestHeaders.Add("X-User-Id", "demo-user-123");
    return client;
});

// MudBlazor UI
builder.Services.AddMudServices();

// Services
builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddScoped<IProjectService, ProjectService>();
builder.Services.AddScoped<IBudgetService, BudgetService>();
builder.Services.AddScoped<IAuthService, MockAuthService>();

// Mock auth for MVP
builder.Services.AddAuthorizationCore();
builder.Services.AddScoped<AuthenticationStateProvider, MockAuthStateProvider>();

await builder.Build().RunAsync();

// ========== MOCK AUTH FOR MVP ==========
public class MockAuthStateProvider : AuthenticationStateProvider
{
    public override Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var identity = new System.Security.Claims.ClaimsIdentity(new[]
        {
            new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "demo@example.com"),
            new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, "demo-user-123"),
            new System.Security.Claims.Claim("name", "Demo User")
        }, "mock");
        
        var user = new System.Security.Claims.ClaimsPrincipal(identity);
        return Task.FromResult(new AuthenticationState(user));
    }
}

public class MockAuthService : IAuthService
{
    public Task<AgentPlatform.Shared.Models.UserProfile?> GetCurrentUserAsync()
    {
        return Task.FromResult<AgentPlatform.Shared.Models.UserProfile?>(new AgentPlatform.Shared.Models.UserProfile
        {
            Id = "demo-user-123",
            DisplayName = "Demo User",
            Email = "demo@example.com",
            CreatedAt = DateTime.Now.AddMonths(-1)
        });
    }

    public Task LoginAsync() => Task.CompletedTask;
    public Task LogoutAsync() => Task.CompletedTask;
}
