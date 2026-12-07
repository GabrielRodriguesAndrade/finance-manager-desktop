using System;
using FinanceManager.Domain.Entities;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.UnitTests.Domain;

public sealed class InvoiceTests
{
    [Fact]
    public void AddItem_CalculatesTotalForTheInvoiceCurrency()
    {
        var userId = Guid.NewGuid();
        var timestamp = DateTimeOffset.UnixEpoch;
        var invoice = new Invoice(
            userId,
            Guid.NewGuid(),
            "BRL",
            new DateOnly(2026, 8, 1),
            new DateOnly(2026, 8, 10),
            timestamp);
        var item = new InvoiceItem(
            userId,
            invoice.Id,
            "Groceries",
            new Money(50.25m, "BRL"),
            new DateOnly(2026, 8, 2),
            1,
            1);

        invoice.AddItem(item, timestamp);

        Assert.Equal(50.25m, invoice.TotalAmount.Amount);
        Assert.Equal("BRL", invoice.TotalAmount.CurrencyCode);
    }

    [Fact]
    public void AddItem_RejectsItemFromAnotherUser()
    {
        var timestamp = DateTimeOffset.UnixEpoch;
        var invoice = new Invoice(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "BRL",
            new DateOnly(2026, 8, 1),
            new DateOnly(2026, 8, 10),
            timestamp);
        var item = new InvoiceItem(
            Guid.NewGuid(),
            invoice.Id,
            "Groceries",
            new Money(50m, "BRL"),
            new DateOnly(2026, 8, 2),
            1,
            1);

        Assert.Throws<InvalidOperationException>(() => invoice.AddItem(item, timestamp));
    }

    [Fact]
    public void AddItem_RejectsTheSameItemTwice()
    {
        var userId = Guid.NewGuid();
        var timestamp = DateTimeOffset.UnixEpoch;
        var invoice = new Invoice(
            userId,
            Guid.NewGuid(),
            "BRL",
            new DateOnly(2026, 8, 1),
            new DateOnly(2026, 8, 10),
            timestamp);
        var item = new InvoiceItem(
            userId,
            invoice.Id,
            "Groceries",
            new Money(50m, "BRL"),
            new DateOnly(2026, 8, 2),
            1,
            1);

        invoice.AddItem(item, timestamp);

        Assert.Throws<InvalidOperationException>(() => invoice.AddItem(item, timestamp));
    }

    [Fact]
    public void CloseThenMarkPaid_CompletesInvoiceLifecycle()
    {
        var invoice = new Invoice(Guid.NewGuid(), Guid.NewGuid(), "BRL", new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 10), DateTimeOffset.UnixEpoch);

        invoice.Close(DateTimeOffset.UnixEpoch.AddDays(1));
        Assert.Equal(FinanceManager.Domain.Enums.InvoiceStatus.Closed, invoice.Status);

        invoice.MarkPaid(DateTimeOffset.UnixEpoch.AddDays(2));
        Assert.Equal(FinanceManager.Domain.Enums.InvoiceStatus.Paid, invoice.Status);
    }

    [Fact]
    public void MarkPaid_OpenInvoiceIsRejected()
    {
        var invoice = new Invoice(Guid.NewGuid(), Guid.NewGuid(), "BRL", new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 10), DateTimeOffset.UnixEpoch);

        Assert.Throws<InvalidOperationException>(() => invoice.MarkPaid(DateTimeOffset.UtcNow));
    }
}
