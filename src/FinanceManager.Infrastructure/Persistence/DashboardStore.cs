using FinanceManager.Application.Dashboard;
using FinanceManager.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinanceManager.Infrastructure.Persistence;

public sealed class DashboardStore(FinanceManagerDbContext dbContext) : IDashboardStore
{
    public async Task<decimal> SumIncomesAsync(Guid userId, string currencyCode, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        await dbContext.Incomes.Where(item => item.UserId == userId && item.Status == TransactionStatus.Confirmed && item.Amount.CurrencyCode == currencyCode && item.OccurredOn >= from && item.OccurredOn <= to).SumAsync(item => (decimal?)item.Amount.Amount, cancellationToken) ?? 0m;

    public async Task<decimal> SumExpensesAsync(Guid userId, string currencyCode, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        await dbContext.Expenses.Where(item => item.UserId == userId && item.Status == TransactionStatus.Confirmed && item.Amount.CurrencyCode == currencyCode && item.OccurredOn >= from && item.OccurredOn <= to).SumAsync(item => (decimal?)item.Amount.Amount, cancellationToken) ?? 0m;

    public async Task<decimal> SumCardExpensesAsync(Guid userId, string currencyCode, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        await dbContext.Expenses.Where(item => item.UserId == userId
            && item.Status == TransactionStatus.Confirmed
            && item.Amount.CurrencyCode == currencyCode
            && item.OccurredOn >= from
            && item.OccurredOn <= to
            && (item.PaymentMethod == PaymentMethod.DebitCard || item.PaymentMethod == PaymentMethod.CreditCard))
            .SumAsync(item => (decimal?)item.Amount.Amount, cancellationToken) ?? 0m;

    public async Task<decimal> SumInvoiceItemsAsync(Guid userId, string currencyCode, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var firstBillingPeriod = new DateOnly(from.Year, from.Month, 1);
        var lastBillingPeriod = new DateOnly(to.Year, to.Month, 1);

        return await (
            from item in dbContext.InvoiceItems
            join invoice in dbContext.Invoices
                on new { item.InvoiceId, item.UserId } equals new { InvoiceId = invoice.Id, invoice.UserId }
            where invoice.UserId == userId
                && invoice.CurrencyCode == currencyCode
                && invoice.Status != InvoiceStatus.Cancelled
                && invoice.BillingPeriod >= firstBillingPeriod
                && invoice.BillingPeriod <= lastBillingPeriod
            select (decimal?)item.Amount.Amount
        ).SumAsync(cancellationToken) ?? 0m;
    }
}
