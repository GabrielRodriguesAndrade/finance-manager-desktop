using FinanceManager.Application.Invoices;
using FinanceManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinanceManager.Infrastructure.Persistence;

public sealed class InvoiceStore(FinanceManagerDbContext dbContext) : IInvoiceStore
{
    public Task<bool> CreditCardMatchesCurrencyAsync(Guid cardId, Guid userId, string currencyCode, CancellationToken cancellationToken) => dbContext.CreditCards.AnyAsync(card => card.Id == cardId && card.UserId == userId && !card.IsArchived && card.CreditLimit.CurrencyCode == currencyCode, cancellationToken);
    public Task<Invoice?> FindByIdAndUserIdAsync(Guid invoiceId, Guid userId, CancellationToken cancellationToken) => dbContext.Invoices.SingleOrDefaultAsync(invoice => invoice.Id == invoiceId && invoice.UserId == userId, cancellationToken);
    public async Task<IReadOnlyList<Invoice>> ListByUserIdAsync(Guid userId, Guid? creditCardId, CancellationToken cancellationToken)
    {
        var query = dbContext.Invoices.Where(invoice => invoice.UserId == userId);
        if (creditCardId.HasValue) query = query.Where(invoice => invoice.CreditCardId == creditCardId.Value);
        return await query.OrderByDescending(invoice => invoice.BillingPeriod).ThenBy(invoice => invoice.DueOn).ToListAsync(cancellationToken);
    }
    public async Task<decimal> SumItemsAsync(Guid invoiceId, Guid userId, CancellationToken cancellationToken) => await dbContext.InvoiceItems.Where(item => item.InvoiceId == invoiceId && item.UserId == userId).SumAsync(item => (decimal?)item.Amount.Amount, cancellationToken) ?? 0m;
    public Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken) => dbContext.Invoices.AddAsync(invoice, cancellationToken).AsTask();
    public Task AddItemAsync(InvoiceItem item, CancellationToken cancellationToken) => dbContext.InvoiceItems.AddAsync(item, cancellationToken).AsTask();
    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
