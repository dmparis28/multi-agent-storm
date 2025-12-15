namespace AgentPlatform.Core.Services;

using AgentPlatform.Core.Interfaces;
using AgentPlatform.Shared.Models;

public class BudgetService : IBudgetService
{
    private readonly IUserRepository _userRepository;
    private const decimal DailyLimit = 25m;
    private const decimal MonthlyLimit = 650m;
    private const decimal HourlyKillSwitch = 20m;

    public BudgetService(IUserRepository userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task<BudgetStatus> GetBudgetStatusAsync(string userId)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        return user?.Budget ?? new BudgetStatus();
    }

    public async Task<bool> CanProcessTaskAsync(string userId, decimal estimatedCost)
    {
        var budget = await GetBudgetStatusAsync(userId);

        if (budget.IsKillSwitchTriggered)
            return false;

        if (budget.DailySpent + estimatedCost > DailyLimit)
            return false;

        if (budget.MonthlySpent + estimatedCost > MonthlyLimit)
            return false;

        return true;
    }

    public async Task RecordSpendingAsync(string userId, decimal amount)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return;

        var newBudget = user.Budget with
        {
            DailySpent = user.Budget.DailySpent + amount,
            MonthlySpent = user.Budget.MonthlySpent + amount,
            HourlySpent = user.Budget.HourlySpent + amount,
            IsKillSwitchTriggered = user.Budget.HourlySpent + amount >= HourlyKillSwitch,
            LastUpdated = DateTime.UtcNow
        };

        await _userRepository.UpdateAsync(user with { Budget = newBudget });
    }

    public async Task<bool> IsKillSwitchTriggeredAsync(string userId)
    {
        var budget = await GetBudgetStatusAsync(userId);
        return budget.IsKillSwitchTriggered || budget.HourlySpent >= HourlyKillSwitch;
    }

    public async Task ResetDailyBudgetAsync(string userId)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return;

        var newBudget = user.Budget with
        {
            DailySpent = 0,
            HourlySpent = 0,
            IsKillSwitchTriggered = false,
            LastUpdated = DateTime.UtcNow
        };

        await _userRepository.UpdateAsync(user with { Budget = newBudget });
    }

    public async Task ResetMonthlyBudgetAsync(string userId)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null) return;

        var newBudget = user.Budget with
        {
            MonthlySpent = 0,
            DailySpent = 0,
            HourlySpent = 0,
            IsKillSwitchTriggered = false,
            LastUpdated = DateTime.UtcNow
        };

        await _userRepository.UpdateAsync(user with { Budget = newBudget });
    }
}
