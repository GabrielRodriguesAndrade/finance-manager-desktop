using FinanceManager.Application.Expenses;
using FinanceManager.Application.Incomes;
using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.Application.Recurring;
public sealed record RecurringTransactionResponse(Guid Id, Guid CategoryId, RecurringTransactionType Type, decimal Amount, string CurrencyCode, RecurrenceFrequency Frequency, DateOnly NextOccurrenceOn, DateOnly? EndsOn, bool IsActive, string? Description);
public sealed record RecurringOccurrenceResponse(Guid RecurrenceId, Guid CategoryId, RecurringTransactionType Type, decimal Amount, string CurrencyCode, DateOnly OccurredOn, string? Description);
public sealed record CreateRecurringTransactionCommand(Guid CategoryId, RecurringTransactionType Type, decimal Amount, string CurrencyCode, RecurrenceFrequency Frequency, DateOnly NextOccurrenceOn, DateOnly? EndsOn, string? Description);
public interface IRecurringTransactionStore
{
    Task<bool> CategoryMatchesAsync(Guid categoryId, Guid userId, RecurringTransactionType type, CancellationToken ct);
    Task AddAsync(RecurringTransaction item, CancellationToken ct);
    Task<IReadOnlyList<RecurringTransaction>> ListAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<RecurringTransaction>> ListDueAsync(Guid userId, DateOnly through, CancellationToken ct);
    Task<RecurringTransaction?> FindAsync(Guid userId, Guid id, CancellationToken ct);
    void Remove(RecurringTransaction item);
    Task SaveChangesAsync(CancellationToken ct);
}

public sealed class RecurringTransactionService(
    IRecurringTransactionStore store, IIncomeStore incomes, IExpenseStore expenses)
{
    public async Task<RecurringTransactionResponse> CreateAsync(Guid userId, CreateRecurringTransactionCommand command, DateTimeOffset now, CancellationToken ct)
    {
        if (!await store.CategoryMatchesAsync(command.CategoryId, userId, command.Type, ct))
            throw new ArgumentException("Invalid category.");

        var item = new RecurringTransaction(userId, command.CategoryId, command.Type,
            new Money(command.Amount, command.CurrencyCode), command.Frequency,
            command.NextOccurrenceOn, command.EndsOn, command.Description, now);
        await store.AddAsync(item, ct);
        await RecordDueAsync(item, DateOnly.FromDateTime(now.LocalDateTime), now, ct);
        await store.SaveChangesAsync(ct);
        return ToResponse(item);
    }

    public async Task SyncDueAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(now.LocalDateTime);
        foreach (var item in await store.ListDueAsync(userId, today, ct))
            await RecordDueAsync(item, today, now, ct);
        await store.SaveChangesAsync(ct);
    }

    public async Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var item = await store.FindAsync(userId, id, ct);
        if (item is null) return false;
        store.Remove(item);
        await store.SaveChangesAsync(ct);
        return true;
    }

    private async Task RecordDueAsync(RecurringTransaction item, DateOnly through, DateTimeOffset now, CancellationToken ct)
    {
        while (item.IsActive && item.NextOccurrenceOn <= through)
        {
            if (item.Type == RecurringTransactionType.Income)
            {
                var income = new Income(item.UserId, item.CategoryId, item.Amount, item.NextOccurrenceOn, item.Description, now);
                income.Confirm(now);
                await incomes.AddAsync(income, ct);
            }
            else
            {
                var expense = new Expense(item.UserId, item.CategoryId, item.Amount, item.NextOccurrenceOn,
                    item.Description, PaymentMethod.Cash, null, 1, now);
                expense.Confirm(now);
                await expenses.AddAsync(expense, ct);
            }

            // Save the dated entry and the updated schedule together so retrying cannot duplicate it.
            item.CompleteOccurrence(now);
        }
    }

    public async Task<IReadOnlyList<RecurringTransactionResponse>> ListAsync(Guid userId, CancellationToken ct) => (await store.ListAsync(userId, ct)).Select(ToResponse).ToList();

    public async Task<IReadOnlyList<RecurringOccurrenceResponse>> ForecastAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 366)
            throw new ArgumentException("Invalid forecast period.");

        var schedules = await store.ListDueAsync(userId, to, ct);
        return schedules.SelectMany(item => item.OccurrencesBetween(from, to).Select(date =>
                new RecurringOccurrenceResponse(item.Id, item.CategoryId, item.Type, item.Amount.Amount,
                    item.Amount.CurrencyCode, date, item.Description)))
            .OrderBy(item => item.OccurredOn).ThenBy(item => item.RecurrenceId).ToList();
    }

    private static RecurringTransactionResponse ToResponse(RecurringTransaction item) => new(item.Id, item.CategoryId, item.Type, item.Amount.Amount, item.Amount.CurrencyCode, item.Frequency, item.NextOccurrenceOn, item.EndsOn, item.IsActive, item.Description);
}
