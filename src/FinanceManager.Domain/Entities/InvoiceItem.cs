using System;
using FinanceManager.Domain.Common;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.Domain.Entities;

public sealed class InvoiceItem : Entity
{
    private InvoiceItem()
    {
        Description = string.Empty;
        Amount = null!;
    }

    public InvoiceItem(
        Guid userId,
        Guid invoiceId,
        string description,
        Money amount,
        DateOnly purchasedOn,
        int installmentNumber,
        int installmentCount,
        Guid? expenseId = null)
    {
        EnsureNotEmpty(userId, nameof(userId));
        EnsureNotEmpty(invoiceId, nameof(invoiceId));
        ArgumentNullException.ThrowIfNull(amount);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(amount.Amount, 0m, nameof(amount));
        ArgumentOutOfRangeException.ThrowIfLessThan(installmentNumber, 1, nameof(installmentNumber));
        ArgumentOutOfRangeException.ThrowIfLessThan(installmentCount, installmentNumber, nameof(installmentCount));

        UserId = userId;
        InvoiceId = invoiceId;
        Description = DomainGuard.RequiredText(description, 200, nameof(description));
        Amount = amount;
        PurchasedOn = purchasedOn;
        InstallmentNumber = installmentNumber;
        InstallmentCount = installmentCount;
        ExpenseId = expenseId;
    }

    public Guid UserId { get; private set; }

    public Guid InvoiceId { get; private set; }
    public Guid? ExpenseId { get; private set; }

    public string Description { get; private set; }

    public Money Amount { get; private set; }

    public DateOnly PurchasedOn { get; private set; }

    public int InstallmentNumber { get; private set; }

    public int InstallmentCount { get; private set; }
}
