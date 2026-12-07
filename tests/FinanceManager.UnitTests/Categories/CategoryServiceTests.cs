using FinanceManager.Application.Categories;
using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;

namespace FinanceManager.UnitTests.Categories;

public sealed class CategoryServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetAsync_CategoryOwnedByAnotherUser_ReturnsNull()
    {
        var ownerId = Guid.NewGuid();
        var foreignUserId = Guid.NewGuid();
        var category = new Category(ownerId, "Housing", CategoryType.Expense, "#123456", null, Now);
        var store = new InMemoryCategoryStore([category]);
        var service = new CategoryService(store);

        var result = await service.GetAsync(category.Id, foreignUserId, CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateAsync_CategoryOwnedByAnotherUser_DoesNotChangeIt()
    {
        var ownerId = Guid.NewGuid();
        var foreignUserId = Guid.NewGuid();
        var category = new Category(ownerId, "Housing", CategoryType.Expense, null, null, Now);
        var store = new InMemoryCategoryStore([category]);
        var service = new CategoryService(store);

        var result = await service.UpdateAsync(category.Id, foreignUserId, new UpdateCategoryCommand("Other", null, null), Now.AddMinutes(1), CancellationToken.None);

        Assert.Null(result);
        Assert.Equal("Housing", category.Name);
    }

    [Fact]
    public async Task CreateAsync_DuplicateNameAndTypeForSameUser_ThrowsConflict()
    {
        var userId = Guid.NewGuid();
        var store = new InMemoryCategoryStore([new Category(userId, "Housing", CategoryType.Expense, null, null, Now)]);
        var service = new CategoryService(store);

        await Assert.ThrowsAsync<CategoryConflictException>(() => service.CreateAsync(userId, new CreateCategoryCommand("Housing", CategoryType.Expense, null, null), Now, CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_ArchivedCategoryNameCanBeReused()
    {
        var userId = Guid.NewGuid();
        var archived = new Category(userId, "Housing", CategoryType.Expense, null, null, Now);
        archived.Archive(Now.AddMinutes(1));
        var store = new InMemoryCategoryStore([archived]);
        var service = new CategoryService(store);

        var result = await service.CreateAsync(userId, new CreateCategoryCommand("Housing", CategoryType.Expense, null, null), Now.AddMinutes(2), CancellationToken.None);

        Assert.Equal("Housing", result.Name);
    }

    private sealed class InMemoryCategoryStore(IEnumerable<Category> categories) : ICategoryStore
    {
        private readonly List<Category> categories = categories.ToList();

        public Task AddAsync(Category category, CancellationToken cancellationToken)
        {
            categories.Add(category);
            return Task.CompletedTask;
        }

        public Task<Category?> FindByIdAndUserIdAsync(Guid categoryId, Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(categories.SingleOrDefault(category => category.Id == categoryId && category.UserId == userId));

        public Task<IReadOnlyList<Category>> ListByUserIdAsync(Guid userId, CategoryType? type, bool includeArchived, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Category>>(categories.Where(category => category.UserId == userId).ToList());

        public Task<bool> NameExistsAsync(Guid userId, string name, CategoryType type, Guid? excludingCategoryId, CancellationToken cancellationToken) =>
            Task.FromResult(categories.Any(category => category.UserId == userId && category.Name == name && category.Type == type && !category.IsArchived && category.Id != excludingCategoryId));

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
