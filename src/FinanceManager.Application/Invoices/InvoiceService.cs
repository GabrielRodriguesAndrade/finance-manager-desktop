using FinanceManager.Application.Expenses;
using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.Application.Invoices;

public sealed record InvoiceResponse(Guid Id, Guid CreditCardId, string CurrencyCode, DateOnly BillingPeriod, DateOnly DueOn, InvoiceStatus Status, decimal TotalAmount);
public sealed record CreateInvoiceCommand(Guid CreditCardId, string CurrencyCode, DateOnly BillingPeriod, DateOnly DueOn);
public sealed record AddInvoiceItemCommand(string Description, decimal Amount, DateOnly PurchasedOn, int InstallmentNumber, int InstallmentCount);

public interface IInvoiceStore
{
    Task<bool> CreditCardMatchesCurrencyAsync(Guid cardId, Guid userId, string currencyCode, CancellationToken cancellationToken);
    Task<Invoice?> FindByIdAndUserIdAsync(Guid invoiceId, Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Invoice>> ListByUserIdAsync(Guid userId, Guid? creditCardId, CancellationToken cancellationToken);
    Task<decimal> SumItemsAsync(Guid invoiceId, Guid userId, CancellationToken cancellationToken);
    Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken);
    Task AddItemAsync(InvoiceItem item, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class InvoiceService(IInvoiceStore invoiceStore, IExpenseStore expenseStore)
{
    public async Task<InvoiceResponse> CreateAsync(Guid userId, CreateInvoiceCommand command, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        var currency = new Money(0m, command.CurrencyCode).CurrencyCode;
        if (!await invoiceStore.CreditCardMatchesCurrencyAsync(command.CreditCardId, userId, currency, cancellationToken)) throw new InvoiceCardNotFoundException();
        var invoice = new Invoice(userId, command.CreditCardId, currency, command.BillingPeriod, command.DueOn, nowUtc);
        if (await expenseStore.FindInvoiceAsync(command.CreditCardId, userId, command.BillingPeriod, cancellationToken) is not null)
            throw new InvoiceAlreadyExistsException();
        await invoiceStore.AddInvoiceAsync(invoice, cancellationToken);
        await invoiceStore.SaveChangesAsync(cancellationToken);
        return new InvoiceResponse(invoice.Id, invoice.CreditCardId, invoice.CurrencyCode, invoice.BillingPeriod, invoice.DueOn, invoice.Status, 0m);
    }

    public async Task<InvoiceResponse?> GetAsync(Guid invoiceId, Guid userId, CancellationToken cancellationToken)
    {
        var invoice = await invoiceStore.FindByIdAndUserIdAsync(invoiceId, userId, cancellationToken);
        return invoice is null ? null : await ToResponseAsync(invoice, cancellationToken);
    }

    public async Task<IReadOnlyList<InvoiceResponse>> ListAsync(Guid userId, Guid? creditCardId, CancellationToken cancellationToken)
    {
        var invoices = await invoiceStore.ListByUserIdAsync(userId, creditCardId, cancellationToken);
        var responses = new List<InvoiceResponse>(invoices.Count);
        foreach (var invoice in invoices) responses.Add(await ToResponseAsync(invoice, cancellationToken));
        return responses;
    }

    public async Task<InvoiceResponse?> AddItemAsync(Guid invoiceId, Guid userId, AddInvoiceItemCommand command, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        var invoice = await invoiceStore.FindByIdAndUserIdAsync(invoiceId, userId, cancellationToken);
        if (invoice is null) return null;
        var item = new InvoiceItem(userId, invoice.Id, command.Description, new Money(command.Amount, invoice.CurrencyCode), command.PurchasedOn, command.InstallmentNumber, command.InstallmentCount);
        invoice.AddItem(item, nowUtc);
        var available = await expenseStore.AvailableCreditAsync(invoice.CreditCardId, userId, invoice.CurrencyCode, cancellationToken);
        if (item.Amount.Amount > available)
            throw new ExpenseCreditLimitExceededException();
        await invoiceStore.AddItemAsync(item, cancellationToken);
        await invoiceStore.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(invoice, cancellationToken);
    }

    public Task<InvoiceResponse?> CloseAsync(Guid invoiceId, Guid userId, DateTimeOffset nowUtc, CancellationToken cancellationToken) =>
        ChangeStatusAsync(invoiceId, userId, invoice => invoice.Close(nowUtc), cancellationToken);

    public Task<InvoiceResponse?> MarkPaidAsync(Guid invoiceId, Guid userId, DateTimeOffset nowUtc, CancellationToken cancellationToken) =>
        ChangeStatusAsync(invoiceId, userId, invoice => invoice.MarkPaid(nowUtc), cancellationToken);

    private async Task<InvoiceResponse?> ChangeStatusAsync(Guid invoiceId, Guid userId, Action<Invoice> change, CancellationToken cancellationToken)
    {
        var invoice = await invoiceStore.FindByIdAndUserIdAsync(invoiceId, userId, cancellationToken);
        if (invoice is null) return null;
        change(invoice);
        await invoiceStore.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(invoice, cancellationToken);
    }

    private async Task<InvoiceResponse> ToResponseAsync(Invoice invoice, CancellationToken cancellationToken) => new(invoice.Id, invoice.CreditCardId, invoice.CurrencyCode, invoice.BillingPeriod, invoice.DueOn, invoice.Status, await invoiceStore.SumItemsAsync(invoice.Id, invoice.UserId, cancellationToken));
}
public sealed class InvoiceCardNotFoundException : Exception { }
public sealed class InvoiceAlreadyExistsException : Exception { }
