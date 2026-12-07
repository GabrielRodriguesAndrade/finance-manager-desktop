using FinanceManager.Application.Incomes;
using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinanceManager.Infrastructure.Persistence;

public sealed class IncomeStore(FinanceManagerDbContext dbContext) : IIncomeStore
{
    public Task<bool> CategoryExistsForUserAsync(Guid categoryId, Guid userId, CancellationToken cancellationToken) =>
        dbContext.Categories.AnyAsync(category => category.Id == categoryId && category.UserId == userId && category.Type == CategoryType.Income && !category.IsArchived, cancellationToken);

    public Task<Income?> FindByIdAndUserIdAsync(Guid incomeId, Guid userId, CancellationToken cancellationToken) =>
        dbContext.Incomes.SingleOrDefaultAsync(income => income.Id == incomeId && income.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<Income>> ListByUserIdAsync(Guid userId, DateOnly? from, DateOnly? to, string? currencyCode, CancellationToken cancellationToken)
    {
        var query = dbContext.Incomes.Where(income => income.UserId == userId);
        if (from.HasValue) query = query.Where(income => income.OccurredOn >= from.Value);
        if (to.HasValue) query = query.Where(income => income.OccurredOn <= to.Value);
        if (!string.IsNullOrWhiteSpace(currencyCode)) query = query.Where(income => income.Amount.CurrencyCode == currencyCode);
        return await query.OrderByDescending(income => income.OccurredOn).ToListAsync(cancellationToken);
    }

    public Task AddAsync(Income income, CancellationToken cancellationToken) => dbContext.Incomes.AddAsync(income, cancellationToken).AsTask();

    public void Remove(Income income) => dbContext.Incomes.Remove(income);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
