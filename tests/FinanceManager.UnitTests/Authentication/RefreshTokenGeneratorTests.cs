using FinanceManager.Infrastructure.Authentication;

namespace FinanceManager.UnitTests.Authentication;

public sealed class RefreshTokenGeneratorTests
{
    [Fact]
    public void GenerateToken_CreatesDistinctTokenAndHash()
    {
        var generator = new RefreshTokenGenerator();
        var first = generator.GenerateToken();
        var second = generator.GenerateToken();

        Assert.NotEqual(first, second);
        Assert.NotEqual(first, generator.HashToken(first));
        Assert.Equal(generator.HashToken(first), generator.HashToken(first));
    }
}
