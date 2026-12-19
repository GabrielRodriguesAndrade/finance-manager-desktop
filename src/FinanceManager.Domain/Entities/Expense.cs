using System;
using FinanceManager.Domain.Common;
using FinanceManager.Domain.Enums;
using FinanceManager.Domain.ValueObjects;

namespace FinanceManager.Domain.Entities;

public sealed class Expense : AuditableEntity
{
    private Expense()
    {
        Amount = null!;
    }

    public Expense(
        Guid userId,
        Guid categoryId,
        Money amount,
        DateOnly occurredOn,
        string? description,
        PaymentMethod paymentMethod,
        Guid? creditCardId,
        int installmentCount,
        DateTimeOffset createdAtUtc,
        Guid? purchaseId = null,
        int installmentNumber = 1)
        : base(createdAtUtc)
    {
        EnsureNotEmpty(userId, nameof(userId));
        EnsureNotEmpty(categoryId, nameof(categoryId));
        ArgumentNullException.ThrowIfNull(amount);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(amount.Amount, 0m, nameof(amount));
        if (!Enum.IsDefined(paymentMethod)) throw new ArgumentOutOfRangeException(nameof(paymentMethod));

        var requiresCard = paymentMethod is PaymentMethod.DebitCard or PaymentMethod.CreditCard;
        if (requiresCard && (!creditCardId.HasValue || creditCardId == Guid.Empty))
        {
            throw new ArgumentException("A card payment must reference a credit card.", nameof(creditCardId));
        }
        if (!requiresCard && creditCardId.HasValue)
        {
            throw new ArgumentException("Only card payments can reference a credit card.", nameof(creditCardId));
        }
        if (paymentMethod == PaymentMethod.CreditCard)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(installmentCount, 1, nameof(installmentCount));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(installmentCount, 120, nameof(installmentCount));
            ArgumentOutOfRangeException.ThrowIfLessThan(installmentNumber, 1, nameof(installmentNumber));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(installmentNumber, installmentCount, nameof(installmentNumber));
        }
        else if (installmentCount != 1 || installmentNumber != 1 || purchaseId.HasValue)
        {
            throw new ArgumentException("Only credit card payments can belong to an installment purchase.", nameof(installmentCount));
        }

        UserId = userId;
        CategoryId = categoryId;
        Amount = amount;
        OccurredOn = occurredOn;
        Description = DomainGuard.OptionalText(description, 500, nameof(description));
        PaymentMethod = paymentMethod;
        CreditCardId = creditCardId;
        InstallmentCount = installmentCount;
        InstallmentNumber = installmentNumber;
        PurchaseId = purchaseId;
        Status = TransactionStatus.Pending;
    }

    public Guid UserId { get; private set; }

    public Guid CategoryId { get; private set; }

    public Money Amount { get; private set; }

    public DateOnly OccurredOn { get; private set; }

    public string? Description { get; private set; }

    public PaymentMethod PaymentMethod { get; private set; }

    public Guid? CreditCardId { get; private set; }

    public int InstallmentCount { get; private set; }

    public int InstallmentNumber { get; private set; }

    public Guid? PurchaseId { get; private set; }

    public TransactionStatus Status { get; private set; }

    public int Version { get; private set; }

    public void Confirm(DateTimeOffset updatedAtUtc)
    {
        EnsurePending();
        Status = TransactionStatus.Confirmed;
        Version++;
        MarkUpdated(updatedAtUtc);
    }

    public void Cancel(DateTimeOffset updatedAtUtc)
    {
        if (Status == TransactionStatus.Cancelled)
            throw new InvalidOperationException("The expense is already cancelled.");
        Status = TransactionStatus.Cancelled;
        Version++;
        MarkUpdated(updatedAtUtc);
    }

    private void EnsurePending()
    {
        if (Status != TransactionStatus.Pending)
        {
            throw new InvalidOperationException("Only a pending expense can change status.");
        }
    }
}
