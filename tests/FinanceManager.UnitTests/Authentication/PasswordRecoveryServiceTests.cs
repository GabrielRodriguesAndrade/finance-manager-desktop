using FinanceManager.Application.Authentication;
using FinanceManager.Domain.Entities;

namespace FinanceManager.UnitTests.Authentication;

public sealed class PasswordRecoveryServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ResetAsync_ValidToken_ChangesPasswordAndRevokesSessions()
    {
        var user = new User("person@example.com", "old-hash", Now.AddDays(-1));
        var store = new FakeStore(user);
        store.RefreshTokens.Add(new RefreshToken(user.Id, Guid.NewGuid(), "refresh-hash", Now.AddDays(1), Now.AddHours(-1)));
        var service = new PasswordRecoveryService(store, new FakeTokenGenerator(), new FakePasswordHasher());
        var token = await service.RequestAsync(user.Email, Now, TimeSpan.FromMinutes(30), CancellationToken.None);

        var succeeded = await service.ResetAsync(token!, "New-password-123!", Now.AddMinutes(1), CancellationToken.None);

        Assert.True(succeeded);
        Assert.Equal("hash:New-password-123!", user.PasswordHash);
        Assert.NotNull(store.ResetTokens.Single().UsedAtUtc);
        Assert.NotNull(store.RefreshTokens.Single().RevokedAtUtc);
    }

    [Fact]
    public async Task ResetAsync_UsedToken_CannotBeReused()
    {
        var user = new User("person@example.com", "old-hash", Now.AddDays(-1));
        var store = new FakeStore(user);
        var service = new PasswordRecoveryService(store, new FakeTokenGenerator(), new FakePasswordHasher());
        var token = await service.RequestAsync(user.Email, Now, TimeSpan.FromMinutes(30), CancellationToken.None);

        Assert.True(await service.ResetAsync(token!, "New-password-123!", Now.AddMinutes(1), CancellationToken.None));
        Assert.False(await service.ResetAsync(token!, "Other-password-456!", Now.AddMinutes(2), CancellationToken.None));
    }

    [Fact]
    public async Task RequestAsync_UnknownEmail_DoesNotCreateToken()
    {
        var store = new FakeStore();
        var service = new PasswordRecoveryService(store, new FakeTokenGenerator(), new FakePasswordHasher());

        var token = await service.RequestAsync("unknown@example.com", Now, TimeSpan.FromMinutes(30), CancellationToken.None);

        Assert.Null(token);
        Assert.Empty(store.ResetTokens);
    }

    private sealed class FakeStore(params User[] users) : IPasswordResetStore
    {
        public List<User> Users { get; } = [.. users];
        public List<PasswordResetToken> ResetTokens { get; } = [];
        public List<RefreshToken> RefreshTokens { get; } = [];
        public Task<User?> FindUserByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken) => Task.FromResult(Users.SingleOrDefault(user => user.NormalizedEmail == normalizedEmail));
        public Task<User?> FindUserByIdAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult(Users.SingleOrDefault(user => user.Id == userId));
        public Task<PasswordResetToken?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) => Task.FromResult(ResetTokens.SingleOrDefault(token => token.TokenHash == tokenHash));
        public Task<IReadOnlyList<PasswordResetToken>> GetActiveResetTokensAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<PasswordResetToken>>(ResetTokens.Where(token => token.UserId == userId && token.IsActive(nowUtc)).ToList());
        public Task<IReadOnlyList<RefreshToken>> GetActiveRefreshTokensAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<RefreshToken>>(RefreshTokens.Where(token => token.UserId == userId && token.IsActive(nowUtc)).ToList());
        public Task AddAsync(PasswordResetToken token, CancellationToken cancellationToken) { ResetTokens.Add(token); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FakeTokenGenerator : IPasswordResetTokenGenerator
    {
        public string GenerateToken() => "reset-token";
        public string HashToken(string token) => $"hash:{token}";
    }

    private sealed class FakePasswordHasher : IPasswordHasher
    {
        public string HashPassword(string password) => $"hash:{password}";
        public bool VerifyPassword(User user, string password) => user.PasswordHash == $"hash:{password}";
    }
}
