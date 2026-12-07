using FinanceManager.Application.Expenses;
using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinanceManager.Infrastructure.Persistence;

public sealed class ExpenseStore(FinanceManagerDbContext dbContext) : IExpenseStore
{
    public Task<bool> CategoryExistsForUserAsync(Guid categoryId, Guid userId, CancellationToken cancellationToken) =>
        dbContext.Categories.AnyAsync(category => category.Id == categoryId && category.UserId == userId && category.Type == CategoryType.Expense && !category.IsArchived, cancellationToken);

    public Task<CreditCard?> FindActiveCreditCardAsync(Guid creditCardId, Guid userId, CancellationToken cancellationToken) =>
        dbContext.CreditCards.SingleOrDefaultAsync(card => card.Id == creditCardId && card.UserId == userId && !card.IsArchived, cancellationToken);

    public async Task<decimal> AvailableCreditAsync(Guid creditCardId, Guid userId, string currencyCode, CancellationToken cancellationToken)
    {
        var creditLimit = await dbContext.CreditCards
            .Where(card => card.Id == creditCardId && card.UserId == userId && !card.IsArchived && card.CreditLimit.CurrencyCode == currencyCode)
            .Select(card => (decimal?)card.CreditLimit.Amount)
            .SingleOrDefaultAsync(cancellationToken) ?? 0m;
        var committed = await CreditCardStore.SumUnpaidInvoiceItemsAsync(dbContext, creditCardId, userId, cancellationToken);
        return Math.Max(creditLimit - committed, 0m);
    }

    public Task<Expense?> FindByIdAndUserIdAsync(Guid expenseId, Guid userId, CancellationToken cancellationToken) =>
        dbContext.Expenses.SingleOrDefaultAsync(expense => expense.Id == expenseId && expense.UserId == userId, cancellationToken);

    public Task<Invoice?> FindInvoiceAsync(Guid creditCardId, Guid userId, DateOnly billingPeriod, CancellationToken cancellationToken) =>
        dbContext.Invoices.Local.FirstOrDefault(invoice => invoice.CreditCardId == creditCardId && invoice.UserId == userId && invoice.BillingPeriod == billingPeriod) is { } tracked
            ? Task.FromResult<Invoice?>(tracked)
            : dbContext.Invoices.SingleOrDefaultAsync(invoice => invoice.CreditCardId == creditCardId && invoice.UserId == userId && invoice.BillingPeriod == billingPeriod, cancellationToken);

    public async Task<IReadOnlyList<Expense>> ListByUserIdAsync(Guid userId, DateOnly? from, DateOnly? to, string? currencyCode, CancellationToken cancellationToken)
    {
        var query = dbContext.Expenses.Where(expense => expense.UserId == userId);
        if (from.HasValue) query = query.Where(expense => expense.OccurredOn >= from.Value);
        if (to.HasValue) query = query.Where(expense => expense.OccurredOn <= to.Value);
        if (!string.IsNullOrWhiteSpace(currencyCode)) query = query.Where(expense => expense.Amount.CurrencyCode == currencyCode);
        return await query.OrderByDescending(expense => expense.OccurredOn).ToListAsync(cancellationToken);
    }

    public Task AddAsync(Expense expense, CancellationToken cancellationToken) => dbContext.Expenses.AddAsync(expense, cancellationToken).AsTask();
    public Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken) => dbContext.Invoices.AddAsync(invoice, cancellationToken).AsTask();
    public Task AddInvoiceItemAsync(InvoiceItem item, CancellationToken cancellationToken) => dbContext.InvoiceItems.AddAsync(item, cancellationToken).AsTask();

    public async Task RemoveOpenInvoiceItemAsync(Guid expenseId, Guid userId, CancellationToken cancellationToken)
    {
        var match = await (
            from item in dbContext.InvoiceItems
            join invoice in dbContext.Invoices on new { item.InvoiceId, item.UserId }
                equals new { InvoiceId = invoice.Id, invoice.UserId }
            where item.ExpenseId == expenseId && item.UserId == userId
            select new { Item = item, invoice.Status }
        ).SingleOrDefaultAsync(cancellationToken);

        if (match is null || match.Status != InvoiceStatus.Open)
            throw new InvalidOperationException("The credit expense requires a linked item on an open invoice.");

        dbContext.InvoiceItems.Remove(match.Item);
    }
    public void Remove(Expense expense) => dbContext.Expenses.Remove(expense);
    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
