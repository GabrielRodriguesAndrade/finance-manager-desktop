using System;

namespace FinanceManager.Domain.Common;

public static class DomainGuard
{
    public static string RequiredText(string value, int maximumLength, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);

        var trimmedValue = value.Trim();
        if (trimmedValue.Length > maximumLength)
        {
            throw new ArgumentOutOfRangeException(parameterName, $"Value cannot exceed {maximumLength} characters.");
        }

        return trimmedValue;
    }

    public static string? OptionalText(string? value, int maximumLength, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return RequiredText(value, maximumLength, parameterName);
    }
}
