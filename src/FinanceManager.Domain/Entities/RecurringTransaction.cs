using System;
using System.Collections.Generic;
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
        if (!Enum.IsDefined(type)) throw new ArgumentOutOfRangeException(nameof(type));
        ArgumentNullException.ThrowIfNull(amount);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(amount.Amount, 0m, nameof(amount));
        if (!Enum.IsDefined(frequency)) throw new ArgumentOutOfRangeException(nameof(frequency));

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
        ScheduleStartOn = nextOccurrenceOn;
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
    public DateOnly? ScheduleStartOn { get; private set; }

    public DateOnly? EndsOn { get; private set; }

    public string? Description { get; private set; }

    public bool IsActive { get; private set; }

    public IEnumerable<DateOnly> OccurrencesBetween(DateOnly from, DateOnly to)
    {
        if (!IsActive) yield break;

        var anchor = ScheduleStartOn ?? NextOccurrenceOn;
        for (DateOnly? next = NextOccurrenceOn; next is { } date && date <= to && (EndsOn is null || date <= EndsOn);
             next = NextScheduledDate(date, anchor))
        {
            if (date >= from) yield return date;
        }
    }

    public void CompleteOccurrence(DateTimeOffset updatedAtUtc)
    {
        ScheduleStartOn ??= NextOccurrenceOn;
        var next = NextScheduledDate(NextOccurrenceOn, ScheduleStartOn.Value);
        if (next is { } date && (EndsOn is null || date <= EndsOn))
            AdvanceTo(date, updatedAtUtc);
        else
            Deactivate(updatedAtUtc);
    }

    private DateOnly? NextScheduledDate(DateOnly current, DateOnly anchor) =>
        Frequency switch
        {
            RecurrenceFrequency.Weekly when current.DayNumber <= DateOnly.MaxValue.DayNumber - 7 => current.AddDays(7),
            RecurrenceFrequency.Monthly when current.Year < 9999 || current.Month < 12 =>
                WithScheduledDay(new DateOnly(current.Year, current.Month, 1).AddMonths(1), anchor.Day),
            RecurrenceFrequency.Yearly when current.Year < 9999 =>
                WithScheduledDay(new DateOnly(current.Year + 1, anchor.Month, 1), anchor.Day),
            _ => null
        };

    private static DateOnly WithScheduledDay(DateOnly month, int day) =>
        month.AddDays(Math.Min(day, DateTime.DaysInMonth(month.Year, month.Month)) - 1);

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
