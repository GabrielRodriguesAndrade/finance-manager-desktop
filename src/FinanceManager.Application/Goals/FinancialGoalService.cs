using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.Application.Goals;

public sealed record FinancialGoalResponse(Guid Id, string Name, decimal TargetAmount, string CurrencyCode, DateOnly TargetDate, FinancialGoalStatus Status);
public sealed record CreateFinancialGoalCommand(string Name, decimal TargetAmount, string CurrencyCode, DateOnly TargetDate);

public interface IFinancialGoalStore
{
    Task<FinancialGoal?> FindByIdAndUserIdAsync(Guid goalId, Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<FinancialGoal>> ListByUserIdAsync(Guid userId, CancellationToken cancellationToken);
    Task AddAsync(FinancialGoal goal, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class FinancialGoalService(IFinancialGoalStore store)
{
    public async Task<FinancialGoalResponse> CreateAsync(Guid userId, CreateFinancialGoalCommand command, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        var goal = new FinancialGoal(userId, command.Name, new Money(command.TargetAmount, command.CurrencyCode), command.TargetDate, nowUtc);
        await store.AddAsync(goal, cancellationToken); await store.SaveChangesAsync(cancellationToken); return ToResponse(goal);
    }
    public async Task<FinancialGoalResponse?> GetAsync(Guid id, Guid userId, CancellationToken cancellationToken) { var goal = await store.FindByIdAndUserIdAsync(id, userId, cancellationToken); return goal is null ? null : ToResponse(goal); }
    public async Task<IReadOnlyList<FinancialGoalResponse>> ListAsync(Guid userId, CancellationToken cancellationToken) => (await store.ListByUserIdAsync(userId, cancellationToken)).Select(ToResponse).ToList();
    public async Task<bool> ChangeStatusAsync(Guid id, Guid userId, FinancialGoalStatus status, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    { var goal = await store.FindByIdAndUserIdAsync(id, userId, cancellationToken); if (goal is null) return false; if (status == FinancialGoalStatus.Achieved) goal.MarkAchieved(nowUtc); else if (status == FinancialGoalStatus.Cancelled) goal.Cancel(nowUtc); else throw new ArgumentOutOfRangeException(nameof(status)); await store.SaveChangesAsync(cancellationToken); return true; }
    private static FinancialGoalResponse ToResponse(FinancialGoal goal) => new(goal.Id, goal.Name, goal.TargetAmount.Amount, goal.TargetAmount.CurrencyCode, goal.TargetDate, goal.Status);
}
