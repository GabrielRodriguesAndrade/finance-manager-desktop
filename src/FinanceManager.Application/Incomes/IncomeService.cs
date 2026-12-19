using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.Application.Incomes;

public sealed record IncomeResponse(Guid Id, Guid CategoryId, decimal Amount, string CurrencyCode, DateOnly OccurredOn, string? Description, TransactionStatus Status);

public sealed record CreateIncomeCommand(Guid CategoryId, decimal Amount, string CurrencyCode, DateOnly OccurredOn, string? Description);

public interface IIncomeStore
{
    Task<bool> CategoryExistsForUserAsync(Guid categoryId, Guid userId, CancellationToken cancellationToken);

    Task<Income?> FindByIdAndUserIdAsync(Guid incomeId, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Income>> ListByUserIdAsync(Guid userId, DateOnly? from, DateOnly? to, string? currencyCode, CancellationToken cancellationToken);

    Task AddAsync(Income income, CancellationToken cancellationToken);

    void Remove(Income income);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class IncomeService(IIncomeStore incomeStore)
{
    public async Task<IncomeResponse> CreateAsync(Guid userId, CreateIncomeCommand command, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.CategoryId == Guid.Empty || !await incomeStore.CategoryExistsForUserAsync(command.CategoryId, userId, cancellationToken))
        {
            throw new IncomeCategoryNotFoundException();
        }

        var income = new Income(userId, command.CategoryId, new Money(command.Amount, command.CurrencyCode), command.OccurredOn, command.Description, nowUtc);
        income.Confirm(nowUtc);
        await incomeStore.AddAsync(income, cancellationToken);
        await incomeStore.SaveChangesAsync(cancellationToken);
        return ToResponse(income);
    }

    public async Task<IncomeResponse?> GetAsync(Guid incomeId, Guid userId, CancellationToken cancellationToken)
    {
        var income = await incomeStore.FindByIdAndUserIdAsync(incomeId, userId, cancellationToken);
        return income is null ? null : ToResponse(income);
    }

    public async Task<IReadOnlyList<IncomeResponse>> ListAsync(Guid userId, DateOnly? from, DateOnly? to, string? currencyCode, CancellationToken cancellationToken)
    {
        if (from.HasValue && to.HasValue && from > to)
        {
            throw new ArgumentException("The start date must not be later than the end date.");
        }

        var incomes = await incomeStore.ListByUserIdAsync(userId, from, to, currencyCode?.Trim().ToUpperInvariant(), cancellationToken);
        return incomes.Select(ToResponse).ToList();
    }

    public async Task<bool> ChangeStatusAsync(Guid incomeId, Guid userId, TransactionStatus status, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        var income = await incomeStore.FindByIdAndUserIdAsync(incomeId, userId, cancellationToken);
        if (income is null)
        {
            return false;
        }

        if (status == TransactionStatus.Confirmed)
        {
            income.Confirm(nowUtc);
        }
        else if (status == TransactionStatus.Cancelled)
        {
            income.Cancel(nowUtc);
        }
        else
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        await incomeStore.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid incomeId, Guid userId, CancellationToken cancellationToken)
    {
        var income = await incomeStore.FindByIdAndUserIdAsync(incomeId, userId, cancellationToken);
        if (income is null) return false;
        incomeStore.Remove(income);
        await incomeStore.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static IncomeResponse ToResponse(Income income) => new(income.Id, income.CategoryId, income.Amount.Amount, income.Amount.CurrencyCode, income.OccurredOn, income.Description, income.Status);
}

public sealed class IncomeCategoryNotFoundException : Exception
{
}
