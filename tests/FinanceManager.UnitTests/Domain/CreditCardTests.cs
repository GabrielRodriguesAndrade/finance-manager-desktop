using FinanceManager.Domain.Entities;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.UnitTests.Domain;

public sealed class CreditCardTests
{
    [Fact]
    public void Constructor_NormalizesCardColor()
    {
        var card = Create("#1a2b3c");

        Assert.Equal("#1A2B3C", card.Color);
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    public void Constructor_RejectsInvalidCardColor(string color)
    {
        Assert.Throws<ArgumentException>(() => Create(color));
    }

    private static CreditCard Create(string color) => new(
        Guid.NewGuid(),
        "Principal",
        new Money(5000m, "BRL"),
        8,
        15,
        color,
        DateTimeOffset.UtcNow);
}
