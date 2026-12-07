using System;
using System.Collections.Generic;
using FinanceManager.Domain.Common;
using FinanceManager.Domain.Enums;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.Domain.Entities;

public sealed class Invoice : AuditableEntity
{
    private readonly List<InvoiceItem> _items = [];

    private Invoice()
    {
        CurrencyCode = string.Empty;
    }

    public Invoice(
        Guid userId,
        Guid creditCardId,
        string currencyCode,
        DateOnly billingPeriod,
        DateOnly dueOn,
        DateTimeOffset createdAtUtc)
        : base(createdAtUtc)
    {
        EnsureNotEmpty(userId, nameof(userId));
        EnsureNotEmpty(creditCardId, nameof(creditCardId));

        if (billingPeriod.Day != 1)
        {
            throw new ArgumentOutOfRangeException(nameof(billingPeriod), "Billing period must start on the first day of a month.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(dueOn, billingPeriod, nameof(dueOn));

        UserId = userId;
        CreditCardId = creditCardId;
        CurrencyCode = new Money(0m, currencyCode).CurrencyCode;
        BillingPeriod = billingPeriod;
        DueOn = dueOn;
        Status = InvoiceStatus.Open;
    }

    public Guid UserId { get; private set; }

    public Guid CreditCardId { get; private set; }

    public string CurrencyCode { get; private set; }

    public DateOnly BillingPeriod { get; private set; }

    public DateOnly DueOn { get; private set; }

    public InvoiceStatus Status { get; private set; }

    public IReadOnlyCollection<InvoiceItem> Items => _items.AsReadOnly();

    public Money TotalAmount
    {
        get
        {
            var total = new Money(0m, CurrencyCode);
            foreach (var item in _items)
            {
                total = total.Add(item.Amount);
            }

            return total;
        }
    }

    public void AddItem(InvoiceItem item, DateTimeOffset updatedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (Status != InvoiceStatus.Open)
        {
            throw new InvalidOperationException("Items can only be added to an open invoice.");
        }

        if (item.InvoiceId != Id || item.UserId != UserId ||
            !string.Equals(item.Amount.CurrencyCode, CurrencyCode, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Invoice item does not belong to this invoice or has a different currency.");
        }

        if (_items.Exists(existingItem => existingItem.Id == item.Id))
        {
            throw new InvalidOperationException("The invoice item has already been added.");
        }

        _items.Add(item);
        MarkUpdated(updatedAtUtc);
    }

    public void Close(DateTimeOffset updatedAtUtc)
    {
        if (Status != InvoiceStatus.Open)
        {
            throw new InvalidOperationException("Only an open invoice can be closed.");
        }

        Status = InvoiceStatus.Closed;
        MarkUpdated(updatedAtUtc);
    }

    public void MarkPaid(DateTimeOffset updatedAtUtc)
    {
        if (Status != InvoiceStatus.Closed)
        {
            throw new InvalidOperationException("Only a closed invoice can be marked as paid.");
        }

        Status = InvoiceStatus.Paid;
        MarkUpdated(updatedAtUtc);
    }
}
