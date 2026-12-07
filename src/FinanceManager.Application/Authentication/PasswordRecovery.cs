using FinanceManager.Domain.Entities;

namespace FinanceManager.Application.Authentication;

public interface IPasswordResetTokenGenerator
{
    string GenerateToken();
    string HashToken(string token);
}

public interface IPasswordResetStore
{
    Task<User?> FindUserByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken);
    Task<User?> FindUserByIdAsync(Guid userId, CancellationToken cancellationToken);
    Task<PasswordResetToken?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);
    Task<IReadOnlyList<PasswordResetToken>> GetActiveResetTokensAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken cancellationToken);
    Task<IReadOnlyList<RefreshToken>> GetActiveRefreshTokensAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken cancellationToken);
    Task AddAsync(PasswordResetToken token, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class PasswordRecoveryService(
    IPasswordResetStore store,
    IPasswordResetTokenGenerator tokenGenerator,
    IPasswordHasher passwordHasher)
{
    public async Task<string?> RequestAsync(string email, DateTimeOffset nowUtc, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        if (lifetime <= TimeSpan.Zero || lifetime > TimeSpan.FromHours(1)) throw new ArgumentOutOfRangeException(nameof(lifetime));
        if (string.IsNullOrWhiteSpace(email)) return null;

        var user = await store.FindUserByNormalizedEmailAsync(email.Trim().ToUpperInvariant(), cancellationToken);
        if (user is not { IsActive: true }) return null;

        foreach (var existing in await store.GetActiveResetTokensAsync(user.Id, nowUtc, cancellationToken)) existing.Revoke(nowUtc);

        var value = tokenGenerator.GenerateToken();
        var token = new PasswordResetToken(user.Id, tokenGenerator.HashToken(value), nowUtc.Add(lifetime), nowUtc);
        await store.AddAsync(token, cancellationToken);
        await store.SaveChangesAsync(cancellationToken);
        return value;
    }

    public async Task<bool> ResetAsync(string tokenValue, string newPassword, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        PasswordPolicy.Validate(newPassword, nameof(newPassword));
        if (string.IsNullOrWhiteSpace(tokenValue)) return false;

        var token = await store.FindByTokenHashAsync(tokenGenerator.HashToken(tokenValue), cancellationToken);
        if (token is null || !token.IsActive(nowUtc)) return false;

        var user = await store.FindUserByIdAsync(token.UserId, cancellationToken);
        if (user is not { IsActive: true }) return false;

        user.ChangePasswordHash(passwordHasher.HashPassword(newPassword), nowUtc);
        token.MarkUsed(nowUtc);

        foreach (var other in await store.GetActiveResetTokensAsync(user.Id, nowUtc, cancellationToken))
        {
            if (other.Id != token.Id) other.Revoke(nowUtc);
        }

        foreach (var session in await store.GetActiveRefreshTokensAsync(user.Id, nowUtc, cancellationToken)) session.Revoke(nowUtc);

        await store.SaveChangesAsync(cancellationToken);
        return true;
    }
}
