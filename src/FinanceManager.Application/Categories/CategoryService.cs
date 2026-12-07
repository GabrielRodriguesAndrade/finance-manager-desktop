using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;

namespace FinanceManager.Application.Categories;

public sealed record CategoryResponse(Guid Id, string Name, CategoryType Type, string? Color, string? Icon, bool IsArchived);

public sealed record CreateCategoryCommand(string Name, CategoryType Type, string? Color, string? Icon);

public sealed record UpdateCategoryCommand(string Name, string? Color, string? Icon);

public interface ICategoryStore
{
    Task<bool> NameExistsAsync(Guid userId, string name, CategoryType type, Guid? excludingCategoryId, CancellationToken cancellationToken);

    Task<Category?> FindByIdAndUserIdAsync(Guid categoryId, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Category>> ListByUserIdAsync(Guid userId, CategoryType? type, bool includeArchived, CancellationToken cancellationToken);

    Task AddAsync(Category category, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class CategoryService(ICategoryStore categoryStore)
{
    public async Task<CategoryResponse?> GetAsync(Guid categoryId, Guid userId, CancellationToken cancellationToken)
    {
        var category = await categoryStore.FindByIdAndUserIdAsync(categoryId, userId, cancellationToken);
        return category is null ? null : ToResponse(category);
    }

    public async Task<IReadOnlyList<CategoryResponse>> ListAsync(Guid userId, CategoryType? type, bool includeArchived, CancellationToken cancellationToken)
    {
        var categories = await categoryStore.ListByUserIdAsync(userId, type, includeArchived, cancellationToken);
        return categories.Select(ToResponse).ToList();
    }

    public async Task<CategoryResponse> CreateAsync(Guid userId, CreateCategoryCommand command, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ValidateType(command.Type);
        var normalizedName = NormalizeName(command.Name);
        if (await categoryStore.NameExistsAsync(userId, normalizedName, command.Type, null, cancellationToken))
        {
            throw new CategoryConflictException();
        }

        var category = new Category(userId, normalizedName, command.Type, command.Color, command.Icon, nowUtc);
        await categoryStore.AddAsync(category, cancellationToken);
        await categoryStore.SaveChangesAsync(cancellationToken);
        return ToResponse(category);
    }

    public async Task<CategoryResponse?> UpdateAsync(Guid categoryId, Guid userId, UpdateCategoryCommand command, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var category = await categoryStore.FindByIdAndUserIdAsync(categoryId, userId, cancellationToken);
        if (category is null)
        {
            return null;
        }

        var normalizedName = NormalizeName(command.Name);
        if (await categoryStore.NameExistsAsync(userId, normalizedName, category.Type, categoryId, cancellationToken))
        {
            throw new CategoryConflictException();
        }

        category.Update(normalizedName, command.Color, command.Icon, nowUtc);
        await categoryStore.SaveChangesAsync(cancellationToken);
        return ToResponse(category);
    }

    public async Task<bool> ArchiveAsync(Guid categoryId, Guid userId, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        var category = await categoryStore.FindByIdAndUserIdAsync(categoryId, userId, cancellationToken);
        if (category is null)
        {
            return false;
        }

        category.Archive(nowUtc);
        await categoryStore.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static CategoryResponse ToResponse(Category category) => new(category.Id, category.Name, category.Type, category.Color, category.Icon, category.IsArchived);

    private static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Category name is required.", nameof(name));
        }

        return name.Trim();
    }

    private static void ValidateType(CategoryType type)
    {
        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type));
        }
    }
}

public sealed class CategoryConflictException : Exception
{
}
