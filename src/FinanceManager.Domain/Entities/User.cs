using System;
using FinanceManager.Domain.Common;

namespace FinanceManager.Domain.Entities;

public sealed class User : AuditableEntity
{
    private User()
    {
        Email = string.Empty;
        NormalizedEmail = string.Empty;
        PasswordHash = string.Empty;
    }

    public User(string email, string passwordHash, DateTimeOffset createdAtUtc)
        : base(createdAtUtc)
    {
        Email = DomainGuard.RequiredText(email, 254, nameof(email));
        PasswordHash = DomainGuard.RequiredText(passwordHash, 512, nameof(passwordHash));
        NormalizedEmail = Email.ToUpperInvariant();
        IsActive = true;
    }

    public string Email { get; private set; }

    public string NormalizedEmail { get; private set; }

    public string PasswordHash { get; private set; }

    public bool IsActive { get; private set; }

    public void ChangePasswordHash(string passwordHash, DateTimeOffset updatedAtUtc)
    {
        PasswordHash = DomainGuard.RequiredText(passwordHash, 512, nameof(passwordHash));
        MarkUpdated(updatedAtUtc);
    }

    public void Deactivate(DateTimeOffset updatedAtUtc)
    {
        IsActive = false;
        MarkUpdated(updatedAtUtc);
    }
}
