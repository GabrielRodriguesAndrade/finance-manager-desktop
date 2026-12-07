using FinanceManager.Domain.Entities;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.Application.CreditCards;

public sealed record CreditCardResponse(Guid Id, string Name, decimal CreditLimit, decimal UsedLimit, decimal AvailableLimit, string CurrencyCode, int ClosingDay, int DueDay, string Color, bool IsArchived);
public sealed record CreateCreditCardCommand(string Name, decimal CreditLimit, string CurrencyCode, int ClosingDay, int DueDay, string? Color);

public interface ICreditCardStore
{
    Task<bool> NameExistsAsync(Guid userId, string name, CancellationToken cancellationToken);
    Task<CreditCard?> FindByIdAndUserIdAsync(Guid cardId, Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CreditCard>> ListByUserIdAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken);
    Task<decimal> SumPendingCreditExpensesAsync(Guid cardId, Guid userId, CancellationToken cancellationToken);
    Task AddAsync(CreditCard card, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class CreditCardService(ICreditCardStore creditCardStore)
{
    public async Task<CreditCardResponse> CreateAsync(Guid userId, CreateCreditCardCommand command, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var name = string.IsNullOrWhiteSpace(command.Name) ? throw new ArgumentException("Card name is required.") : command.Name.Trim();
        if (await creditCardStore.NameExistsAsync(userId, name, cancellationToken)) throw new CreditCardConflictException();
        var card = new CreditCard(userId, name, new Money(command.CreditLimit, command.CurrencyCode), command.ClosingDay, command.DueDay, command.Color ?? "#0F766E", nowUtc);
        await creditCardStore.AddAsync(card, cancellationToken);
        await creditCardStore.SaveChangesAsync(cancellationToken);
        return ToResponse(card, 0m);
    }

    public async Task<CreditCardResponse?> GetAsync(Guid cardId, Guid userId, CancellationToken cancellationToken)
    {
        var card = await creditCardStore.FindByIdAndUserIdAsync(cardId, userId, cancellationToken);
        return card is null ? null : ToResponse(card, await creditCardStore.SumPendingCreditExpensesAsync(card.Id, userId, cancellationToken));
    }

    public async Task<IReadOnlyList<CreditCardResponse>> ListAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken)
    {
        var cards = await creditCardStore.ListByUserIdAsync(userId, includeArchived, cancellationToken);
        var responses = new List<CreditCardResponse>(cards.Count);
        foreach (var card in cards)
        {
            responses.Add(ToResponse(card, await creditCardStore.SumPendingCreditExpensesAsync(card.Id, userId, cancellationToken)));
        }
        return responses;
    }

    public async Task<bool> ArchiveAsync(Guid cardId, Guid userId, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        var card = await creditCardStore.FindByIdAndUserIdAsync(cardId, userId, cancellationToken);
        if (card is null) return false;
        card.Archive(nowUtc);
        await creditCardStore.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static CreditCardResponse ToResponse(CreditCard card, decimal usedLimit)
    {
        var normalizedUsed = Math.Clamp(usedLimit, 0m, card.CreditLimit.Amount);
        return new(card.Id, card.Name, card.CreditLimit.Amount, normalizedUsed, card.CreditLimit.Amount - normalizedUsed, card.CreditLimit.CurrencyCode, card.ClosingDay, card.DueDay, card.Color, card.IsArchived);
    }
}
public sealed class CreditCardConflictException : Exception { }
