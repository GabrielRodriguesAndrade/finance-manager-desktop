using System;
using FinanceManager.Domain.Common;

namespace FinanceManager.Domain.Entities;

public sealed class RefreshToken : Entity
{
    private RefreshToken()
    {
        TokenHash = string.Empty;
    }

    public RefreshToken(
        Guid userId,
        Guid familyId,
        string tokenHash,
        DateTimeOffset expiresAtUtc,
        DateTimeOffset createdAtUtc)
    {
        EnsureNotEmpty(userId, nameof(userId));
        EnsureNotEmpty(familyId, nameof(familyId));

        UserId = userId;
        FamilyId = familyId;
        TokenHash = DomainGuard.RequiredText(tokenHash, 512, nameof(tokenHash));
        CreatedAtUtc = EnsureUtc(createdAtUtc, nameof(createdAtUtc));
        ExpiresAtUtc = EnsureUtc(expiresAtUtc, nameof(expiresAtUtc));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(ExpiresAtUtc, CreatedAtUtc, nameof(expiresAtUtc));
    }

    public Guid UserId { get; private set; }

    public Guid FamilyId { get; private set; }

    public string TokenHash { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public DateTimeOffset? UsedAtUtc { get; private set; }

    public DateTimeOffset? RevokedAtUtc { get; private set; }

    public Guid? ReplacedByTokenId { get; private set; }

    public int Version { get; private set; }

    public bool IsActive(DateTimeOffset nowUtc)
    {
        return RevokedAtUtc is null && ExpiresAtUtc > EnsureUtc(nowUtc, nameof(nowUtc));
    }

    public void MarkUsed(DateTimeOffset usedAtUtc)
    {
        if (UsedAtUtc is not null || RevokedAtUtc is not null)
        {
            throw new InvalidOperationException("A refresh token can only be used once.");
        }

        var utcTimestamp = EnsureUtc(usedAtUtc, nameof(usedAtUtc));
        if (utcTimestamp >= ExpiresAtUtc)
        {
            throw new InvalidOperationException("An expired refresh token cannot be used.");
        }

        UsedAtUtc = utcTimestamp;
        Version++;
    }

    public void Revoke(DateTimeOffset revokedAtUtc, Guid? replacedByTokenId = null)
    {
        if (replacedByTokenId is { } replacementId)
        {
            EnsureNotEmpty(replacementId, nameof(replacedByTokenId));
        }

        RevokedAtUtc = EnsureUtc(revokedAtUtc, nameof(revokedAtUtc));
        ReplacedByTokenId = replacedByTokenId;
        Version++;
    }

    private static DateTimeOffset EnsureUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must use UTC.", parameterName);
        }

        return value;
    }
}
