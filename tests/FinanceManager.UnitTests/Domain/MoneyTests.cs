using System;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.UnitTests.Domain;

public sealed class MoneyTests
{
    [Fact]
    public void Constructor_RejectsAmountWithMoreThanTwoDecimalPlaces()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Money(10.001m, "BRL"));
    }

    [Fact]
    public void Add_RejectsDifferentCurrencies()
    {
        var brl = new Money(10m, "BRL");
        var usd = new Money(10m, "USD");

        Assert.Throws<InvalidOperationException>(() => brl.Add(usd));
    }

    [Fact]
    public void Constructor_NormalizesCurrencyCode()
    {
        var money = new Money(10m, " brl ");

        Assert.Equal("BRL", money.CurrencyCode);
    }
}
