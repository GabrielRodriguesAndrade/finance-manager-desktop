using FinanceManager.Application.Recurring;
using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;
using Microsoft.EntityFrameworkCore;
namespace FinanceManager.Infrastructure.Persistence;
public sealed class RecurringTransactionStore(FinanceManagerDbContext db) : IRecurringTransactionStore
{ public Task<bool> CategoryMatchesAsync(Guid categoryId, Guid userId, RecurringTransactionType type, CancellationToken ct) => db.Categories.AnyAsync(x => x.Id == categoryId && x.UserId == userId && !x.IsArchived && ((type == RecurringTransactionType.Income && x.Type == CategoryType.Income) || (type == RecurringTransactionType.Expense && x.Type == CategoryType.Expense)), ct); public Task AddAsync(RecurringTransaction item, CancellationToken ct) => db.RecurringTransactions.AddAsync(item, ct).AsTask(); public async Task<IReadOnlyList<RecurringTransaction>> ListAsync(Guid userId, CancellationToken ct) => await db.RecurringTransactions.Where(x => x.UserId == userId).OrderBy(x => x.NextOccurrenceOn).ToListAsync(ct); public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct); }
