using System;
using System.Linq;
using FinanceManager.Domain.Common;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.Domain.Entities;

public sealed class CreditCard : AuditableEntity
{
    private CreditCard()
    {
        Name = string.Empty;
        Color = string.Empty;
        CreditLimit = null!;
    }

    public CreditCard(
        Guid userId,
        string name,
        Money creditLimit,
        int closingDay,
        int dueDay,
        string color,
        DateTimeOffset createdAtUtc)
        : base(createdAtUtc)
    {
        EnsureNotEmpty(userId, nameof(userId));
        ArgumentNullException.ThrowIfNull(creditLimit);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(creditLimit.Amount, 0m, nameof(creditLimit));
        ArgumentOutOfRangeException.ThrowIfLessThan(closingDay, 1, nameof(closingDay));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(closingDay, 31, nameof(closingDay));
        ArgumentOutOfRangeException.ThrowIfLessThan(dueDay, 1, nameof(dueDay));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(dueDay, 31, nameof(dueDay));

        UserId = userId;
        Name = DomainGuard.RequiredText(name, 100, nameof(name));
        CreditLimit = creditLimit;
        ClosingDay = closingDay;
        DueDay = dueDay;
        Color = NormalizeColor(color);
    }

    public Guid UserId { get; private set; }

    public string Name { get; private set; }

    public Money CreditLimit { get; private set; }

    public int ClosingDay { get; private set; }

    public int DueDay { get; private set; }

    public string Color { get; private set; }

    public bool IsArchived { get; private set; }

    public void Archive(DateTimeOffset updatedAtUtc)
    {
        IsArchived = true;
        MarkUpdated(updatedAtUtc);
    }

    private static string NormalizeColor(string color)
    {
        var value = color?.Trim() ?? string.Empty;
        if (value.Length != 7 || value[0] != '#' || value[1..].Any(character => !Uri.IsHexDigit(character)))
        {
            throw new ArgumentException("Card color must use the #RRGGBB format.", nameof(color));
        }

        return value.ToUpperInvariant();
    }
}
