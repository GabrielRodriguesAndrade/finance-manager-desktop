using System;
using FinanceManager.Domain.Common;
using FinanceManager.Domain.Enums;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.Domain.Entities;

public sealed class FinancialGoal : AuditableEntity
{
    private FinancialGoal()
    {
        Name = string.Empty;
        TargetAmount = null!;
    }

    public FinancialGoal(
        Guid userId,
        string name,
        Money targetAmount,
        DateOnly targetDate,
        DateTimeOffset createdAtUtc)
        : base(createdAtUtc)
    {
        EnsureNotEmpty(userId, nameof(userId));
        ArgumentNullException.ThrowIfNull(targetAmount);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(targetAmount.Amount, 0m, nameof(targetAmount));

        UserId = userId;
        Name = DomainGuard.RequiredText(name, 100, nameof(name));
        TargetAmount = targetAmount;
        TargetDate = targetDate;
        Status = FinancialGoalStatus.Active;
    }

    public Guid UserId { get; private set; }

    public string Name { get; private set; }

    public Money TargetAmount { get; private set; }

    public DateOnly TargetDate { get; private set; }

    public FinancialGoalStatus Status { get; private set; }

    public void MarkAchieved(DateTimeOffset updatedAtUtc)
    {
        if (Status != FinancialGoalStatus.Active)
        {
            throw new InvalidOperationException("Only an active goal can be marked as achieved.");
        }

        Status = FinancialGoalStatus.Achieved;
        MarkUpdated(updatedAtUtc);
    }

    public void Cancel(DateTimeOffset updatedAtUtc)
    {
        if (Status != FinancialGoalStatus.Active)
        {
            throw new InvalidOperationException("Only an active goal can be cancelled.");
        }

        Status = FinancialGoalStatus.Cancelled;
        MarkUpdated(updatedAtUtc);
    }
}
