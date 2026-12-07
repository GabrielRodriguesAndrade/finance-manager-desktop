using System;
using FinanceManager.Domain.Common;
using FinanceManager.Domain.Enums;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.Domain.Entities;

public sealed class RecurringTransaction : AuditableEntity
{
    private RecurringTransaction()
    {
        Amount = null!;
    }

    public RecurringTransaction(
        Guid userId,
        Guid categoryId,
        RecurringTransactionType type,
        Money amount,
        RecurrenceFrequency frequency,
        DateOnly nextOccurrenceOn,
        DateOnly? endsOn,
        string? description,
        DateTimeOffset createdAtUtc)
        : base(createdAtUtc)
    {
        EnsureNotEmpty(userId, nameof(userId));
        EnsureNotEmpty(categoryId, nameof(categoryId));
        ArgumentOutOfRangeException.ThrowIfEqual(type, default, nameof(type));
        ArgumentNullException.ThrowIfNull(amount);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(amount.Amount, 0m, nameof(amount));
        ArgumentOutOfRangeException.ThrowIfEqual(frequency, default, nameof(frequency));

        if (endsOn is { } endDate)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(endDate, nextOccurrenceOn, nameof(endsOn));
        }

        UserId = userId;
        CategoryId = categoryId;
        Type = type;
        Amount = amount;
        Frequency = frequency;
        NextOccurrenceOn = nextOccurrenceOn;
        EndsOn = endsOn;
        Description = DomainGuard.OptionalText(description, 500, nameof(description));
        IsActive = true;
    }

    public Guid UserId { get; private set; }

    public Guid CategoryId { get; private set; }

    public RecurringTransactionType Type { get; private set; }

    public Money Amount { get; private set; }

    public RecurrenceFrequency Frequency { get; private set; }

    public DateOnly NextOccurrenceOn { get; private set; }

    public DateOnly? EndsOn { get; private set; }

    public string? Description { get; private set; }

    public bool IsActive { get; private set; }

    public void AdvanceTo(DateOnly nextOccurrenceOn, DateTimeOffset updatedAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(nextOccurrenceOn, NextOccurrenceOn, nameof(nextOccurrenceOn));

        if (EndsOn is { } endDate && nextOccurrenceOn > endDate)
        {
            IsActive = false;
        }

        NextOccurrenceOn = nextOccurrenceOn;
        MarkUpdated(updatedAtUtc);
    }

    public void Deactivate(DateTimeOffset updatedAtUtc)
    {
        IsActive = false;
        MarkUpdated(updatedAtUtc);
    }
}
