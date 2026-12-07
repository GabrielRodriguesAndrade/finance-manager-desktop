using FinanceManager.Application.Invoices;

namespace FinanceManager.UnitTests.Invoices;

public sealed class InstallmentCalculatorTests
{
    [Fact]
    public void Split_DistributesCentsAndPreservesExactTotal()
    {
        var result = InstallmentCalculator.Split(100m, 3);
        Assert.Equal([33.34m, 33.33m, 33.33m], result);
        Assert.Equal(100m, result.Sum());
    }
}
