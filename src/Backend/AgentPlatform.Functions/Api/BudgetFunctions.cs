namespace AgentPlatform.Functions.Api;

using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using AgentPlatform.Core.Interfaces;
using AgentPlatform.Shared.DTOs;

public class BudgetFunctions
{
    private readonly IBudgetService _budgetService;

    public BudgetFunctions(IBudgetService budgetService)
    {
        _budgetService = budgetService;
    }

    [Function("GetBudget")]
    public async Task<HttpResponseData> GetBudget(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "budget")] HttpRequestData req)
    {
        var userId = GetUserId(req);
        if (string.IsNullOrEmpty(userId))
        {
            var unauthorized = req.CreateResponse(HttpStatusCode.Unauthorized);
            await unauthorized.WriteAsJsonAsync(new ApiError { Code = "UNAUTHORIZED", Message = "Authentication required" });
            return unauthorized;
        }

        var budget = await _budgetService.GetBudgetStatusAsync(userId);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new BudgetResponse
        {
            DailyLimit = budget.DailyLimit,
            MonthlyLimit = budget.MonthlyLimit,
            DailySpent = budget.DailySpent,
            MonthlySpent = budget.MonthlySpent,
            DailyRemaining = budget.DailyLimit - budget.DailySpent,
            MonthlyRemaining = budget.MonthlyLimit - budget.MonthlySpent,
            IsLimited = budget.IsKillSwitchTriggered,
            HourlyRate = budget.HourlySpent,
            KillSwitchLimit = budget.HourlyKillSwitch
        });
        return response;
    }

    [Function("GetKillSwitchStatus")]
    public async Task<HttpResponseData> GetKillSwitchStatus(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "budget/killswitch")] HttpRequestData req)
    {
        var userId = GetUserId(req);
        if (string.IsNullOrEmpty(userId))
        {
            var unauthorized = req.CreateResponse(HttpStatusCode.Unauthorized);
            await unauthorized.WriteAsJsonAsync(new ApiError { Code = "UNAUTHORIZED", Message = "Authentication required" });
            return unauthorized;
        }

        var isTriggered = await _budgetService.IsKillSwitchTriggeredAsync(userId);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new { IsTriggered = isTriggered });
        return response;
    }

    private static string? GetUserId(HttpRequestData req)
    {
        if (req.Headers.TryGetValues("X-User-Id", out var values))
            return values.FirstOrDefault();
        return null;
    }
}
