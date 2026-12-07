using FinanceManager.Application.Goals;
using FinanceManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;
namespace FinanceManager.Infrastructure.Persistence;
public sealed class FinancialGoalStore(FinanceManagerDbContext db) : IFinancialGoalStore
{ public Task<FinancialGoal?> FindByIdAndUserIdAsync(Guid id, Guid userId, CancellationToken ct) => db.FinancialGoals.SingleOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct); public async Task<IReadOnlyList<FinancialGoal>> ListByUserIdAsync(Guid userId, CancellationToken ct) => await db.FinancialGoals.Where(x => x.UserId == userId).OrderBy(x => x.TargetDate).ToListAsync(ct); public Task AddAsync(FinancialGoal goal, CancellationToken ct) => db.FinancialGoals.AddAsync(goal, ct).AsTask(); public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct); }
