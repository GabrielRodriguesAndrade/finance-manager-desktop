using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;
using FinanceManager.Domain.ValueObjects;
using FinanceManager.Application.Invoices;

namespace FinanceManager.Application.Expenses;

public sealed record ExpenseResponse(Guid Id, Guid CategoryId, decimal Amount, string CurrencyCode, DateOnly OccurredOn, string? Description, TransactionStatus Status, PaymentMethod PaymentMethod, Guid? CreditCardId, int InstallmentCount, int InstallmentNumber, Guid? PurchaseId);

public sealed record CreateExpenseCommand(Guid CategoryId, decimal Amount, string CurrencyCode, DateOnly OccurredOn, string? Description, PaymentMethod PaymentMethod, Guid? CreditCardId, int InstallmentCount = 1);

public interface IExpenseStore
{
    Task<bool> CategoryExistsForUserAsync(Guid categoryId, Guid userId, CancellationToken cancellationToken);
    Task<CreditCard?> FindActiveCreditCardAsync(Guid creditCardId, Guid userId, CancellationToken cancellationToken);
    Task<decimal> AvailableCreditAsync(Guid creditCardId, Guid userId, string currencyCode, CancellationToken cancellationToken);
    Task<Invoice?> FindInvoiceAsync(Guid creditCardId, Guid userId, DateOnly billingPeriod, CancellationToken cancellationToken);
    Task<Expense?> FindByIdAndUserIdAsync(Guid expenseId, Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Expense>> ListByUserIdAsync(Guid userId, DateOnly? from, DateOnly? to, string? currencyCode, CancellationToken cancellationToken);
    Task AddAsync(Expense expense, CancellationToken cancellationToken);
    Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken);
    Task AddInvoiceItemAsync(InvoiceItem item, CancellationToken cancellationToken);
    Task RemoveOpenInvoiceItemAsync(Guid expenseId, Guid userId, CancellationToken cancellationToken);
    void Remove(Expense expense);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class ExpenseService(IExpenseStore expenseStore)
{
    public async Task<ExpenseResponse> CreateAsync(Guid userId, CreateExpenseCommand command, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.CategoryId == Guid.Empty || !await expenseStore.CategoryExistsForUserAsync(command.CategoryId, userId, cancellationToken))
        {
            throw new ExpenseCategoryNotFoundException();
        }

        CreditCard? creditCard = null;
        if (command.PaymentMethod is PaymentMethod.DebitCard or PaymentMethod.CreditCard)
        {
            if (!command.CreditCardId.HasValue ||
                (creditCard = await expenseStore.FindActiveCreditCardAsync(command.CreditCardId.Value, userId, cancellationToken)) is null)
            {
                throw new ExpenseCreditCardNotFoundException();
            }
        }

        var total = new Money(command.Amount, command.CurrencyCode);
        if (command.PaymentMethod == PaymentMethod.CreditCard &&
            await expenseStore.AvailableCreditAsync(command.CreditCardId!.Value, userId, total.CurrencyCode, cancellationToken) < total.Amount)
        {
            throw new ExpenseCreditLimitExceededException();
        }

        var installmentAmounts = command.PaymentMethod == PaymentMethod.CreditCard && command.InstallmentCount > 1
            ? InstallmentCalculator.Split(total.Amount, command.InstallmentCount)
            : [total.Amount];
        var purchaseId = command.PaymentMethod == PaymentMethod.CreditCard ? Guid.NewGuid() : (Guid?)null;
        var expenses = installmentAmounts.Select((amount, index) => new Expense(
            userId,
            command.CategoryId,
            new Money(amount, total.CurrencyCode),
            command.OccurredOn.AddMonths(index),
            command.Description,
            command.PaymentMethod,
            command.CreditCardId,
            command.InstallmentCount,
            nowUtc,
            purchaseId,
            index + 1)).ToList();
        foreach (var expense in expenses)
        {
            expense.Confirm(nowUtc);
            await expenseStore.AddAsync(expense, cancellationToken);
        }

        if (command.PaymentMethod == PaymentMethod.CreditCard)
        {
            var billingPeriod = CalculateBillingPeriod(command.OccurredOn, creditCard!.ClosingDay);
            foreach (var expense in expenses)
            {
                var invoice = await expenseStore.FindInvoiceAsync(creditCard.Id, userId, billingPeriod, cancellationToken);
                while (invoice is not null && invoice.Status != InvoiceStatus.Open)
                {
                    billingPeriod = billingPeriod.AddMonths(1);
                    invoice = await expenseStore.FindInvoiceAsync(creditCard.Id, userId, billingPeriod, cancellationToken);
                }

                if (invoice is null)
                {
                    invoice = new Invoice(userId, creditCard.Id, total.CurrencyCode, billingPeriod, CalculateDueOn(billingPeriod, creditCard.ClosingDay, creditCard.DueDay), nowUtc);
                    await expenseStore.AddInvoiceAsync(invoice, cancellationToken);
                }

                var item = new InvoiceItem(userId, invoice.Id, InvoiceDescription(command.Description), expense.Amount, command.OccurredOn, expense.InstallmentNumber, expense.InstallmentCount, expense.Id);
                invoice.AddItem(item, nowUtc);
                await expenseStore.AddInvoiceItemAsync(item, cancellationToken);
                if (expense.InstallmentNumber < expense.InstallmentCount)
                    billingPeriod = billingPeriod.AddMonths(1);
            }
        }

        await expenseStore.SaveChangesAsync(cancellationToken);
        return ToResponse(expenses[0]);
    }

    public async Task<ExpenseResponse?> GetAsync(Guid expenseId, Guid userId, CancellationToken cancellationToken)
    {
        var expense = await expenseStore.FindByIdAndUserIdAsync(expenseId, userId, cancellationToken);
        return expense is null ? null : ToResponse(expense);
    }

    public async Task<IReadOnlyList<ExpenseResponse>> ListAsync(Guid userId, DateOnly? from, DateOnly? to, string? currencyCode, CancellationToken cancellationToken)
    {
        if (from.HasValue && to.HasValue && from > to)
        {
            throw new ArgumentException("The start date must not be later than the end date.");
        }

        var expenses = await expenseStore.ListByUserIdAsync(userId, from, to, currencyCode?.Trim().ToUpperInvariant(), cancellationToken);
        return expenses.Select(ToResponse).ToList();
    }

    public async Task<bool> ChangeStatusAsync(Guid expenseId, Guid userId, TransactionStatus status, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        var expense = await expenseStore.FindByIdAndUserIdAsync(expenseId, userId, cancellationToken);
        if (expense is null) return false;
        if (status == TransactionStatus.Confirmed) expense.Confirm(nowUtc);
        else if (status == TransactionStatus.Cancelled)
        {
            expense.Cancel(nowUtc);
            if (expense.PaymentMethod == PaymentMethod.CreditCard)
                await expenseStore.RemoveOpenInvoiceItemAsync(expense.Id, userId, cancellationToken);
        }
        else throw new ArgumentOutOfRangeException(nameof(status));
        await expenseStore.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid expenseId, Guid userId, CancellationToken cancellationToken)
    {
        var expense = await expenseStore.FindByIdAndUserIdAsync(expenseId, userId, cancellationToken);
        if (expense is null) return false;
        if (expense.PaymentMethod == PaymentMethod.CreditCard && expense.Status != TransactionStatus.Cancelled)
            await expenseStore.RemoveOpenInvoiceItemAsync(expense.Id, userId, cancellationToken);
        expenseStore.Remove(expense);
        await expenseStore.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static ExpenseResponse ToResponse(Expense expense) => new(expense.Id, expense.CategoryId, expense.Amount.Amount, expense.Amount.CurrencyCode, expense.OccurredOn, expense.Description, expense.Status, expense.PaymentMethod, expense.CreditCardId, expense.InstallmentCount, expense.InstallmentNumber, expense.PurchaseId);

    private static DateOnly CalculateBillingPeriod(DateOnly occurredOn, int closingDay)
    {
        var period = new DateOnly(occurredOn.Year, occurredOn.Month, 1);
        return occurredOn.Day > Math.Min(closingDay, DateTime.DaysInMonth(occurredOn.Year, occurredOn.Month)) ? period.AddMonths(1) : period;
    }

    private static DateOnly CalculateDueOn(DateOnly billingPeriod, int closingDay, int dueDay)
    {
        var duePeriod = dueDay <= closingDay ? billingPeriod.AddMonths(1) : billingPeriod;
        return new DateOnly(duePeriod.Year, duePeriod.Month, Math.Min(dueDay, DateTime.DaysInMonth(duePeriod.Year, duePeriod.Month)));
    }

    private static string InvoiceDescription(string? description)
    {
        var value = string.IsNullOrWhiteSpace(description) ? "Compra no crédito" : description.Trim();
        return value.Length <= 200 ? value : value[..200];
    }
}

public sealed class ExpenseCategoryNotFoundException : Exception
{
}

public sealed class ExpenseCreditCardNotFoundException : Exception
{
}

public sealed class ExpenseCreditLimitExceededException : Exception
{
}
