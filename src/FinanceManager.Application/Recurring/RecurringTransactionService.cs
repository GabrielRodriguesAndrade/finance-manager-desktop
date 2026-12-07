using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.Application.Recurring;
public sealed record RecurringTransactionResponse(Guid Id, Guid CategoryId, RecurringTransactionType Type, decimal Amount, string CurrencyCode, RecurrenceFrequency Frequency, DateOnly NextOccurrenceOn, DateOnly? EndsOn, bool IsActive, string? Description);
public sealed record CreateRecurringTransactionCommand(Guid CategoryId, RecurringTransactionType Type, decimal Amount, string CurrencyCode, RecurrenceFrequency Frequency, DateOnly NextOccurrenceOn, DateOnly? EndsOn, string? Description);
public interface IRecurringTransactionStore { Task<bool> CategoryMatchesAsync(Guid categoryId, Guid userId, RecurringTransactionType type, CancellationToken ct); Task AddAsync(RecurringTransaction item, CancellationToken ct); Task<IReadOnlyList<RecurringTransaction>> ListAsync(Guid userId, CancellationToken ct); Task SaveChangesAsync(CancellationToken ct); }
public sealed class RecurringTransactionService(IRecurringTransactionStore store)
{
    public async Task<RecurringTransactionResponse> CreateAsync(Guid userId, CreateRecurringTransactionCommand command, DateTimeOffset now, CancellationToken ct)
    { if (!await store.CategoryMatchesAsync(command.CategoryId, userId, command.Type, ct)) throw new ArgumentException("Invalid category."); var item = new RecurringTransaction(userId, command.CategoryId, command.Type, new Money(command.Amount, command.CurrencyCode), command.Frequency, command.NextOccurrenceOn, command.EndsOn, command.Description, now); await store.AddAsync(item, ct); await store.SaveChangesAsync(ct); return ToResponse(item); }
    public async Task<IReadOnlyList<RecurringTransactionResponse>> ListAsync(Guid userId, CancellationToken ct) => (await store.ListAsync(userId, ct)).Select(ToResponse).ToList();
    private static RecurringTransactionResponse ToResponse(RecurringTransaction item) => new(item.Id, item.CategoryId, item.Type, item.Amount.Amount, item.Amount.CurrencyCode, item.Frequency, item.NextOccurrenceOn, item.EndsOn, item.IsActive, item.Description);
}
