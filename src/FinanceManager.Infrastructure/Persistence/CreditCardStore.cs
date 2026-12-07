using FinanceManager.Application.CreditCards;
using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinanceManager.Infrastructure.Persistence;

public sealed class CreditCardStore(FinanceManagerDbContext dbContext) : ICreditCardStore
{
    public Task<bool> NameExistsAsync(Guid userId, string name, CancellationToken cancellationToken) => dbContext.CreditCards.AnyAsync(card => card.UserId == userId && card.Name == name, cancellationToken);
    public Task<CreditCard?> FindByIdAndUserIdAsync(Guid cardId, Guid userId, CancellationToken cancellationToken) => dbContext.CreditCards.SingleOrDefaultAsync(card => card.Id == cardId && card.UserId == userId, cancellationToken);
    public async Task<IReadOnlyList<CreditCard>> ListByUserIdAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken) => await dbContext.CreditCards.Where(card => card.UserId == userId && (includeArchived || !card.IsArchived)).OrderBy(card => card.Name).ToListAsync(cancellationToken);
    public Task<decimal> SumUnpaidCreditAsync(Guid cardId, Guid userId, CancellationToken cancellationToken) =>
        SumUnpaidInvoiceItemsAsync(dbContext, cardId, userId, cancellationToken);

    internal static async Task<decimal> SumUnpaidInvoiceItemsAsync(
        FinanceManagerDbContext dbContext, Guid cardId, Guid userId, CancellationToken cancellationToken) =>
        await (
            from item in dbContext.InvoiceItems
            join invoice in dbContext.Invoices on new { item.InvoiceId, item.UserId }
                equals new { InvoiceId = invoice.Id, invoice.UserId }
            where invoice.CreditCardId == cardId && invoice.UserId == userId
                && (invoice.Status == InvoiceStatus.Open || invoice.Status == InvoiceStatus.Closed)
            select (decimal?)item.Amount.Amount
        ).SumAsync(cancellationToken) ?? 0m;
    public Task AddAsync(CreditCard card, CancellationToken cancellationToken) => dbContext.CreditCards.AddAsync(card, cancellationToken).AsTask();
    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
