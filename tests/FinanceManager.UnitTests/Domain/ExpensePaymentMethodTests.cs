using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.UnitTests.Domain;

public sealed class ExpensePaymentMethodTests
{
    [Theory]
    [InlineData(PaymentMethod.DebitCard)]
    [InlineData(PaymentMethod.CreditCard)]
    public void Constructor_CardPaymentRequiresCard(PaymentMethod paymentMethod)
    {
        Assert.Throws<ArgumentException>(() => Create(paymentMethod, null));
    }

    [Theory]
    [InlineData(PaymentMethod.Pix)]
    [InlineData(PaymentMethod.Cash)]
    public void Constructor_NonCardPaymentRejectsCard(PaymentMethod paymentMethod)
    {
        Assert.Throws<ArgumentException>(() => Create(paymentMethod, Guid.NewGuid()));
    }

    [Fact]
    public void Constructor_CreditCardPaymentKeepsSelectedCard()
    {
        var cardId = Guid.NewGuid();

        var expense = Create(PaymentMethod.CreditCard, cardId);

        Assert.Equal(PaymentMethod.CreditCard, expense.PaymentMethod);
        Assert.Equal(cardId, expense.CreditCardId);
        Assert.Equal(1, expense.InstallmentCount);
    }

    [Fact]
    public void Constructor_CreditCardPaymentKeepsInstallmentCount()
    {
        var expense = Create(PaymentMethod.CreditCard, Guid.NewGuid(), 12);

        Assert.Equal(12, expense.InstallmentCount);
    }

    [Fact]
    public void Constructor_CreditCardInstallmentKeepsPurchaseAndPosition()
    {
        var purchaseId = Guid.NewGuid();
        var expense = new Expense(Guid.NewGuid(), Guid.NewGuid(), new Money(25m, "BRL"), new DateOnly(2026, 9, 20), "Compra", PaymentMethod.CreditCard, Guid.NewGuid(), 12, DateTimeOffset.UtcNow, purchaseId, 2);

        Assert.Equal(purchaseId, expense.PurchaseId);
        Assert.Equal(2, expense.InstallmentNumber);
    }

    [Fact]
    public void Constructor_NonCreditCardPaymentRejectsInstallments()
    {
        Assert.Throws<ArgumentException>(() => Create(PaymentMethod.DebitCard, Guid.NewGuid(), 2));
    }

    private static Expense Create(PaymentMethod paymentMethod, Guid? cardId, int installmentCount = 1) => new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        new Money(25m, "BRL"),
        new DateOnly(2026, 8, 20),
        "Compra",
        paymentMethod,
        cardId,
        installmentCount,
        DateTimeOffset.UtcNow);
}
