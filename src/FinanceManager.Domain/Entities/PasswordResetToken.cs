using System;
using FinanceManager.Domain.Common;

namespace FinanceManager.Domain.Entities;

public sealed class PasswordResetToken : Entity
{
    private PasswordResetToken()
    {
        TokenHash = string.Empty;
    }

    public PasswordResetToken(Guid userId, string tokenHash, DateTimeOffset expiresAtUtc, DateTimeOffset createdAtUtc)
        : base(Guid.NewGuid())
    {
        if (userId == Guid.Empty) throw new ArgumentException("User is required.", nameof(userId));
        if (string.IsNullOrWhiteSpace(tokenHash)) throw new ArgumentException("Token hash is required.", nameof(tokenHash));
        if (expiresAtUtc <= createdAtUtc) throw new ArgumentException("Expiration must be after creation.", nameof(expiresAtUtc));

        UserId = userId;
        TokenHash = tokenHash;
        ExpiresAtUtc = expiresAtUtc;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; }
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UsedAtUtc { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }
    public int Version { get; private set; }

    public bool IsActive(DateTimeOffset nowUtc) => UsedAtUtc is null && RevokedAtUtc is null && ExpiresAtUtc > nowUtc;

    public void MarkUsed(DateTimeOffset nowUtc)
    {
        if (!IsActive(nowUtc)) throw new InvalidOperationException("Password reset token is not active.");
        UsedAtUtc = nowUtc;
        Version++;
    }

    public void Revoke(DateTimeOffset nowUtc)
    {
        if (UsedAtUtc is not null || RevokedAtUtc is not null) return;
        RevokedAtUtc = nowUtc;
        Version++;
    }
}
