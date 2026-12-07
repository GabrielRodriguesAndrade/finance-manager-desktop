using System;
using FinanceManager.Domain.Common;
using FinanceManager.Domain.Enums;

namespace FinanceManager.Domain.Entities;

public sealed class Category : AuditableEntity
{
    private Category()
    {
        Name = string.Empty;
    }

    public Category(
        Guid userId,
        string name,
        CategoryType type,
        string? color,
        string? icon,
        DateTimeOffset createdAtUtc)
        : base(createdAtUtc)
    {
        EnsureNotEmpty(userId, nameof(userId));
        ArgumentOutOfRangeException.ThrowIfEqual(type, default, nameof(type));

        UserId = userId;
        Name = DomainGuard.RequiredText(name, 100, nameof(name));
        Type = type;
        Color = NormalizeColor(color);
        Icon = DomainGuard.OptionalText(icon, 50, nameof(icon));
    }

    public Guid UserId { get; private set; }

    public string Name { get; private set; }

    public CategoryType Type { get; private set; }

    public string? Color { get; private set; }

    public string? Icon { get; private set; }

    public bool IsArchived { get; private set; }

    public void Archive(DateTimeOffset updatedAtUtc)
    {
        IsArchived = true;
        MarkUpdated(updatedAtUtc);
    }

    public void Update(string name, string? color, string? icon, DateTimeOffset updatedAtUtc)
    {
        if (IsArchived)
        {
            throw new InvalidOperationException("An archived category cannot be updated.");
        }

        Name = DomainGuard.RequiredText(name, 100, nameof(name));
        Color = NormalizeColor(color);
        Icon = DomainGuard.OptionalText(icon, 50, nameof(icon));
        MarkUpdated(updatedAtUtc);
    }

    private static string? NormalizeColor(string? color)
    {
        var normalizedColor = DomainGuard.OptionalText(color, 7, nameof(color));
        if (normalizedColor is null)
        {
            return null;
        }

        if (normalizedColor.Length != 7 || normalizedColor[0] != '#' ||
            !IsHexadecimal(normalizedColor[1]) ||
            !IsHexadecimal(normalizedColor[2]) ||
            !IsHexadecimal(normalizedColor[3]) ||
            !IsHexadecimal(normalizedColor[4]) ||
            !IsHexadecimal(normalizedColor[5]) ||
            !IsHexadecimal(normalizedColor[6]))
        {
            throw new ArgumentException("Color must use the #RRGGBB format.", nameof(color));
        }

        return normalizedColor.ToUpperInvariant();
    }

    private static bool IsHexadecimal(char value)
    {
        return value is >= '0' and <= '9' or >= 'A' and <= 'F' or >= 'a' and <= 'f';
    }
}
