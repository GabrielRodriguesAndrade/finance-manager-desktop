using FinanceManager.Application.Categories;
using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinanceManager.Infrastructure.Persistence;

public sealed class CategoryStore(FinanceManagerDbContext dbContext) : ICategoryStore
{
    public Task<bool> NameExistsAsync(Guid userId, string name, CategoryType type, Guid? excludingCategoryId, CancellationToken cancellationToken) =>
        dbContext.Categories.AnyAsync(category =>
            category.UserId == userId &&
            category.Type == type &&
            category.Name == name &&
            !category.IsArchived &&
            (!excludingCategoryId.HasValue || category.Id != excludingCategoryId.Value), cancellationToken);

    public Task<Category?> FindByIdAndUserIdAsync(Guid categoryId, Guid userId, CancellationToken cancellationToken) =>
        dbContext.Categories.SingleOrDefaultAsync(category => category.Id == categoryId && category.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<Category>> ListByUserIdAsync(Guid userId, CategoryType? type, bool includeArchived, CancellationToken cancellationToken)
    {
        var query = dbContext.Categories.Where(category => category.UserId == userId);
        if (type.HasValue)
        {
            query = query.Where(category => category.Type == type.Value);
        }

        if (!includeArchived)
        {
            query = query.Where(category => !category.IsArchived);
        }

        return await query.OrderBy(category => category.Name).ToListAsync(cancellationToken);
    }

    public Task AddAsync(Category category, CancellationToken cancellationToken) => dbContext.Categories.AddAsync(category, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
