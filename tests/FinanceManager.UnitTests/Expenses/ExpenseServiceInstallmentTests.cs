using FinanceManager.Application.Expenses;
using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;

namespace FinanceManager.UnitTests.Expenses;

public sealed class ExpenseServiceInstallmentTests
{
    [Fact]
    public async Task CreateAsync_CreditPurchaseCreatesMonthlyInstallmentsAndCommitsTotal()
    {
        var userId = Guid.NewGuid();
        var cardId = Guid.NewGuid();
        var store = new FakeExpenseStore(userId) { AvailableCredit = 500m };
        var service = new ExpenseService(store);

        var result = await service.CreateAsync(
            userId,
            new CreateExpenseCommand(Guid.NewGuid(), 100m, "BRL", new DateOnly(2026, 8, 20), "Compra", PaymentMethod.CreditCard, cardId, 3),
            DateTimeOffset.UtcNow,
            CancellationToken.None);

        Assert.Equal(3, store.Added.Count);
        Assert.Equal([33.34m, 33.33m, 33.33m], store.Added.Select(expense => expense.Amount.Amount));
        Assert.Equal([new DateOnly(2026, 8, 20), new DateOnly(2026, 9, 20), new DateOnly(2026, 10, 20)], store.Added.Select(expense => expense.OccurredOn));
        Assert.Equal([1, 2, 3], store.Added.Select(expense => expense.InstallmentNumber));
        Assert.Single(store.Added.Select(expense => expense.PurchaseId).Distinct());
        Assert.Equal(1, result.InstallmentNumber);
        Assert.Equal(3, result.InstallmentCount);
        Assert.Equal(3, store.Invoices.Count);
        Assert.Equal([new DateOnly(2026, 9, 1), new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 1)], store.Invoices.Select(invoice => invoice.BillingPeriod));
        Assert.Equal([33.34m, 33.33m, 33.33m], store.InvoiceItems.Select(item => item.Amount.Amount));
    }

    [Fact]
    public async Task CreateAsync_CreditPurchaseAboveAvailableLimitIsRejected()
    {
        var userId = Guid.NewGuid();
        var cardId = Guid.NewGuid();
        var service = new ExpenseService(new FakeExpenseStore(userId) { AvailableCredit = 99m });

        await Assert.ThrowsAsync<ExpenseCreditLimitExceededException>(() => service.CreateAsync(
            userId,
            new CreateExpenseCommand(Guid.NewGuid(), 100m, "BRL", new DateOnly(2026, 8, 20), "Compra", PaymentMethod.CreditCard, cardId, 2),
            DateTimeOffset.UtcNow,
            CancellationToken.None));
    }

    private sealed class FakeExpenseStore(Guid userId) : IExpenseStore
    {
        public decimal AvailableCredit { get; init; }
        public List<Expense> Added { get; } = [];
        public List<Invoice> Invoices { get; } = [];
        public List<InvoiceItem> InvoiceItems { get; } = [];

        public Task<bool> CategoryExistsForUserAsync(Guid categoryId, Guid userId, CancellationToken cancellationToken) => Task.FromResult(true);
        public Task<CreditCard?> FindActiveCreditCardAsync(Guid creditCardId, Guid requestedUserId, CancellationToken cancellationToken) => Task.FromResult<CreditCard?>(new CreditCard(userId, "Card", new FinanceManager.Domain.ValueObjects.Money(1000m, "BRL"), 8, 18, "#123456", DateTimeOffset.UtcNow));
        public Task<decimal> AvailableCreditAsync(Guid creditCardId, Guid userId, string currencyCode, CancellationToken cancellationToken) => Task.FromResult(AvailableCredit);
        public Task<Invoice?> FindInvoiceAsync(Guid creditCardId, Guid requestedUserId, DateOnly billingPeriod, CancellationToken cancellationToken) => Task.FromResult(Invoices.SingleOrDefault(invoice => invoice.BillingPeriod == billingPeriod));
        public Task<Expense?> FindByIdAndUserIdAsync(Guid expenseId, Guid userId, CancellationToken cancellationToken) => Task.FromResult<Expense?>(null);
        public Task<IReadOnlyList<Expense>> ListByUserIdAsync(Guid userId, DateOnly? from, DateOnly? to, string? currencyCode, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Expense>>([]);
        public Task AddAsync(Expense expense, CancellationToken cancellationToken) { Added.Add(expense); return Task.CompletedTask; }
        public Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken) { Invoices.Add(invoice); return Task.CompletedTask; }
        public Task AddInvoiceItemAsync(InvoiceItem item, CancellationToken cancellationToken) { InvoiceItems.Add(item); return Task.CompletedTask; }
        public Task RemoveOpenInvoiceItemAsync(Guid expenseId, Guid userId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void Remove(Expense expense) { }
        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
