using FinanceManager.Domain.Entities;

namespace FinanceManager.Application.Authentication;

public sealed record RefreshTokenSession(string RefreshToken, AccessToken AccessToken);

public interface IRefreshTokenStore
{
    Task<RefreshToken?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);

    Task<User?> FindUserByIdAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<RefreshToken>> GetActiveTokensByFamilyIdAsync(Guid familyId, DateTimeOffset nowUtc, CancellationToken cancellationToken);

    Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IRefreshTokenGenerator
{
    string GenerateToken();

    string HashToken(string token);
}

public sealed class RefreshTokenService(
    IRefreshTokenStore refreshTokenStore,
    IRefreshTokenGenerator refreshTokenGenerator,
    IAccessTokenGenerator accessTokenGenerator)
{
    public async Task<RefreshTokenSession> CreateAsync(User user, DateTimeOffset nowUtc, TimeSpan refreshTokenLifetime, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ValidateLifetime(refreshTokenLifetime);
        var issuedToken = CreateToken(user, Guid.NewGuid(), nowUtc, refreshTokenLifetime);
        await refreshTokenStore.AddAsync(issuedToken.Token, cancellationToken);
        await refreshTokenStore.SaveChangesAsync(cancellationToken);
        return issuedToken.Session;
    }

    public async Task<RefreshTokenSession?> RotateAsync(string refreshToken, DateTimeOffset nowUtc, TimeSpan refreshTokenLifetime, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refreshToken);
        ValidateLifetime(refreshTokenLifetime);

        var token = await refreshTokenStore.FindByTokenHashAsync(refreshTokenGenerator.HashToken(refreshToken), cancellationToken);
        if (token is null)
        {
            return null;
        }

        if (!token.IsActive(nowUtc))
        {
            if (token.UsedAtUtc is not null)
            {
                await RevokeFamilyAsync(token.FamilyId, nowUtc, cancellationToken);
            }

            return null;
        }

        var user = await refreshTokenStore.FindUserByIdAsync(token.UserId, cancellationToken);
        if (user is not { IsActive: true })
        {
            token.Revoke(nowUtc);
            await refreshTokenStore.SaveChangesAsync(cancellationToken);
            return null;
        }

        var replacement = CreateToken(user, token.FamilyId, nowUtc, refreshTokenLifetime);
        await refreshTokenStore.AddAsync(replacement.Token, cancellationToken);
        token.MarkUsed(nowUtc);
        token.Revoke(nowUtc, replacement.Token.Id);
        await refreshTokenStore.SaveChangesAsync(cancellationToken);
        return replacement.Session;
    }

    public async Task RevokeAsync(string refreshToken, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var token = await refreshTokenStore.FindByTokenHashAsync(refreshTokenGenerator.HashToken(refreshToken), cancellationToken);
        if (token is null || !token.IsActive(nowUtc))
        {
            return;
        }

        token.Revoke(nowUtc);
        await refreshTokenStore.SaveChangesAsync(cancellationToken);
    }

    private IssuedRefreshToken CreateToken(User user, Guid familyId, DateTimeOffset nowUtc, TimeSpan refreshTokenLifetime)
    {
        var value = refreshTokenGenerator.GenerateToken();
        var refreshToken = new RefreshToken(user.Id, familyId, refreshTokenGenerator.HashToken(value), nowUtc.Add(refreshTokenLifetime), nowUtc);
        return new IssuedRefreshToken(new RefreshTokenSession(value, accessTokenGenerator.Generate(user, nowUtc)), refreshToken);
    }

    private async Task RevokeFamilyAsync(Guid familyId, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        var activeTokens = await refreshTokenStore.GetActiveTokensByFamilyIdAsync(familyId, nowUtc, cancellationToken);
        foreach (var activeToken in activeTokens)
        {
            activeToken.Revoke(nowUtc);
        }

        await refreshTokenStore.SaveChangesAsync(cancellationToken);
    }

    private static void ValidateLifetime(TimeSpan refreshTokenLifetime)
    {
        if (refreshTokenLifetime <= TimeSpan.Zero || refreshTokenLifetime > TimeSpan.FromDays(31))
        {
            throw new ArgumentOutOfRangeException(nameof(refreshTokenLifetime));
        }
    }

    private sealed record IssuedRefreshToken(RefreshTokenSession Session, RefreshToken Token);
}
