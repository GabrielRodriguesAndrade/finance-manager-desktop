using System;

namespace FinanceManager.Domain.ValueObjects;

public sealed record Money
{
    public const decimal MaximumAmount = 9_999_999_999_999_999.99m;

    public Money(decimal amount, string currencyCode)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount, nameof(amount));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, MaximumAmount, nameof(amount));

        if (decimal.Round(amount, 2, MidpointRounding.ToEven) != amount)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount cannot have more than two decimal places.");
        }

        Amount = amount;
        CurrencyCode = NormalizeCurrencyCode(currencyCode);
    }

    public decimal Amount { get; }

    public string CurrencyCode { get; }

    public Money Add(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (!string.Equals(CurrencyCode, other.CurrencyCode, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Amounts with different currencies cannot be combined.");
        }

        return new Money(Amount + other.Amount, CurrencyCode);
    }

    private static string NormalizeCurrencyCode(string currencyCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currencyCode);

        var normalizedCode = currencyCode.Trim().ToUpperInvariant();
        if (normalizedCode.Length != 3 ||
            !IsAsciiLetter(normalizedCode[0]) ||
            !IsAsciiLetter(normalizedCode[1]) ||
            !IsAsciiLetter(normalizedCode[2]))
        {
            throw new ArgumentException("Currency code must contain three ISO 4217 letters.", nameof(currencyCode));
        }

        return normalizedCode;
    }

    private static bool IsAsciiLetter(char value)
    {
        return value is >= 'A' and <= 'Z';
    }
}
