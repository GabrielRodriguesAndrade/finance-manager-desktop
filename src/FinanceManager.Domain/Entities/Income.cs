using System;
using FinanceManager.Domain.Common;
using FinanceManager.Domain.Enums;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.Domain.Entities;

public sealed class Income : AuditableEntity
{
    private Income()
    {
        Amount = null!;
    }

    public Income(
        Guid userId,
        Guid categoryId,
        Money amount,
        DateOnly occurredOn,
        string? description,
        DateTimeOffset createdAtUtc)
        : base(createdAtUtc)
    {
        EnsureNotEmpty(userId, nameof(userId));
        EnsureNotEmpty(categoryId, nameof(categoryId));
        ArgumentNullException.ThrowIfNull(amount);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(amount.Amount, 0m, nameof(amount));

        UserId = userId;
        CategoryId = categoryId;
        Amount = amount;
        OccurredOn = occurredOn;
        Description = DomainGuard.OptionalText(description, 500, nameof(description));
        Status = TransactionStatus.Pending;
    }

    public Guid UserId { get; private set; }

    public Guid CategoryId { get; private set; }

    public Money Amount { get; private set; }

    public DateOnly OccurredOn { get; private set; }

    public string? Description { get; private set; }

    public TransactionStatus Status { get; private set; }

    public int Version { get; private set; }

    public void Confirm(DateTimeOffset updatedAtUtc)
    {
        EnsurePending();
        Status = TransactionStatus.Confirmed;
        Version++;
        MarkUpdated(updatedAtUtc);
    }

    public void Cancel(DateTimeOffset updatedAtUtc)
    {
        if (Status == TransactionStatus.Cancelled)
            throw new InvalidOperationException("The income is already cancelled.");
        Status = TransactionStatus.Cancelled;
        Version++;
        MarkUpdated(updatedAtUtc);
    }

    private void EnsurePending()
    {
        if (Status != TransactionStatus.Pending)
        {
            throw new InvalidOperationException("Only a pending income can change status.");
        }
    }
}
