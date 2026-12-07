using FinanceManager.Domain.Enums;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.Application.Dashboard;

public sealed record DashboardResponse(string CurrencyCode, DateOnly From, DateOnly To, decimal ConfirmedIncome, decimal ConfirmedExpense, decimal ConfirmedCardExpense, decimal Balance);

public interface IDashboardStore
{
    Task<decimal> SumIncomesAsync(Guid userId, string currencyCode, DateOnly from, DateOnly to, CancellationToken cancellationToken);
    Task<decimal> SumExpensesAsync(Guid userId, string currencyCode, DateOnly from, DateOnly to, CancellationToken cancellationToken);
    Task<decimal> SumCardExpensesAsync(Guid userId, string currencyCode, DateOnly from, DateOnly to, CancellationToken cancellationToken);
    Task<decimal> SumInvoiceItemsAsync(Guid userId, string currencyCode, DateOnly from, DateOnly to, CancellationToken cancellationToken);
}

public sealed class DashboardService(IDashboardStore dashboardStore)
{
    public async Task<DashboardResponse> GetAsync(Guid userId, string currencyCode, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (from > to) throw new ArgumentException("The start date must not be later than the end date.");
        var normalizedCurrency = new Money(0m, currencyCode).CurrencyCode;
        var income = await dashboardStore.SumIncomesAsync(userId, normalizedCurrency, from, to, cancellationToken);
        var confirmedTransactions = await dashboardStore.SumExpensesAsync(userId, normalizedCurrency, from, to, cancellationToken);
        var cardTransactions = await dashboardStore.SumCardExpensesAsync(userId, normalizedCurrency, from, to, cancellationToken);
        var invoiceItems = await dashboardStore.SumInvoiceItemsAsync(userId, normalizedCurrency, from, to, cancellationToken);
        var expense = confirmedTransactions + invoiceItems;
        var cardExpense = cardTransactions + invoiceItems;
        return new DashboardResponse(normalizedCurrency, from, to, income, expense, cardExpense, income - expense);
    }
}
