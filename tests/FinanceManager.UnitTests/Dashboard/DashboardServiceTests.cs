using FinanceManager.Application.Dashboard;

namespace FinanceManager.UnitTests.Dashboard;

public sealed class DashboardServiceTests
{
    [Fact]
    public async Task GetAsync_UsesOneCurrencyAndCalculatesBalance()
    {
        var store = new FakeDashboardStore { Income = 150m, Expense = 40m, CardExpense = 15m, InvoiceExpense = 25m };
        var service = new DashboardService(store);

        var result = await service.GetAsync(Guid.NewGuid(), "brl", new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 31), CancellationToken.None);

        Assert.Equal("BRL", result.CurrencyCode);
        Assert.Equal(65m, result.ConfirmedExpense);
        Assert.Equal(40m, result.ConfirmedCardExpense);
        Assert.Equal(85m, result.Balance);
    }

    [Fact]
    public async Task GetAsync_InvalidDateRange_RejectsBeforeQueryingStore()
    {
        var service = new DashboardService(new FakeDashboardStore());

        await Assert.ThrowsAsync<ArgumentException>(() => service.GetAsync(Guid.NewGuid(), "BRL", new DateOnly(2026, 9, 1), new DateOnly(2026, 8, 1), CancellationToken.None));
    }

    private sealed class FakeDashboardStore : IDashboardStore
    {
        public decimal Income { get; init; }
        public decimal Expense { get; init; }
        public decimal CardExpense { get; init; }
        public decimal InvoiceExpense { get; init; }
        public Task<decimal> SumIncomesAsync(Guid userId, string currencyCode, DateOnly from, DateOnly to, CancellationToken cancellationToken) => Task.FromResult(Income);
        public Task<decimal> SumExpensesAsync(Guid userId, string currencyCode, DateOnly from, DateOnly to, CancellationToken cancellationToken) => Task.FromResult(Expense);
        public Task<decimal> SumCardExpensesAsync(Guid userId, string currencyCode, DateOnly from, DateOnly to, CancellationToken cancellationToken) => Task.FromResult(CardExpense);
        public Task<decimal> SumInvoiceItemsAsync(Guid userId, string currencyCode, DateOnly from, DateOnly to, CancellationToken cancellationToken) => Task.FromResult(InvoiceExpense);
    }
}
