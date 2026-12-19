using FinanceManager.Application.Recurring;
using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;
using Microsoft.EntityFrameworkCore;
namespace FinanceManager.Infrastructure.Persistence;
public sealed class RecurringTransactionStore(FinanceManagerDbContext db) : IRecurringTransactionStore
{
    public Task<bool> CategoryMatchesAsync(Guid categoryId, Guid userId, RecurringTransactionType type, CancellationToken ct) =>
        db.Categories.AnyAsync(category => category.Id == categoryId && category.UserId == userId && !category.IsArchived &&
            ((type == RecurringTransactionType.Income && category.Type == CategoryType.Income) ||
             (type == RecurringTransactionType.Expense && category.Type == CategoryType.Expense)), ct);

    public Task AddAsync(RecurringTransaction item, CancellationToken ct) => db.RecurringTransactions.AddAsync(item, ct).AsTask();

    public async Task<IReadOnlyList<RecurringTransaction>> ListAsync(Guid userId, CancellationToken ct) =>
        await db.RecurringTransactions.Where(item => item.UserId == userId).OrderBy(item => item.NextOccurrenceOn).ToListAsync(ct);

    public async Task<IReadOnlyList<RecurringTransaction>> ListDueAsync(Guid userId, DateOnly through, CancellationToken ct) =>
        await db.RecurringTransactions.Where(item => item.UserId == userId && item.IsActive && item.NextOccurrenceOn <= through).ToListAsync(ct);

    public Task<RecurringTransaction?> FindAsync(Guid userId, Guid id, CancellationToken ct) =>
        db.RecurringTransactions.SingleOrDefaultAsync(item => item.UserId == userId && item.Id == id, ct);

    public void Remove(RecurringTransaction item) => db.RecurringTransactions.Remove(item);

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
