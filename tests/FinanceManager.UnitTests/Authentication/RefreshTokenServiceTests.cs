using FinanceManager.Application.Authentication;
using FinanceManager.Domain.Entities;

namespace FinanceManager.UnitTests.Authentication;

public sealed class RefreshTokenServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RotateAsync_ReusedToken_RevokesTheEntireActiveFamily()
    {
        var store = new InMemoryRefreshTokenStore();
        var user = new User("alice@example.com", "hash", Now);
        store.Users.Add(user);
        var service = CreateService(store);

        var initialSession = await service.CreateAsync(user, Now, TimeSpan.FromDays(30), CancellationToken.None);
        var rotatedSession = await service.RotateAsync(initialSession.RefreshToken, Now.AddMinutes(1), TimeSpan.FromDays(30), CancellationToken.None);
        var reusedSession = await service.RotateAsync(initialSession.RefreshToken, Now.AddMinutes(2), TimeSpan.FromDays(30), CancellationToken.None);

        Assert.NotNull(rotatedSession);
        Assert.Null(reusedSession);
        Assert.All(store.Tokens.Where(token => token.FamilyId == store.Tokens[0].FamilyId), token => Assert.NotNull(token.RevokedAtUtc));
    }

    [Fact]
    public async Task RevokeAsync_ValidToken_RevokesTokenWithoutPersistingItsValue()
    {
        var store = new InMemoryRefreshTokenStore();
        var user = new User("alice@example.com", "hash", Now);
        store.Users.Add(user);
        var service = CreateService(store);

        var session = await service.CreateAsync(user, Now, TimeSpan.FromDays(30), CancellationToken.None);
        await service.RevokeAsync(session.RefreshToken, Now.AddMinutes(1), CancellationToken.None);

        var token = Assert.Single(store.Tokens);
        Assert.NotEqual(session.RefreshToken, token.TokenHash);
        Assert.NotNull(token.RevokedAtUtc);
    }

    private static RefreshTokenService CreateService(InMemoryRefreshTokenStore store) =>
        new(store, new DeterministicRefreshTokenGenerator(), new FakeAccessTokenGenerator());

    private sealed class InMemoryRefreshTokenStore : IRefreshTokenStore
    {
        public List<User> Users { get; } = [];
        public List<RefreshToken> Tokens { get; } = [];

        public Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken)
        {
            Tokens.Add(refreshToken);
            return Task.CompletedTask;
        }

        public Task<RefreshToken?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) =>
            Task.FromResult(Tokens.SingleOrDefault(token => token.TokenHash == tokenHash));

        public Task<User?> FindUserByIdAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Users.SingleOrDefault(user => user.Id == userId));

        public Task<IReadOnlyList<RefreshToken>> GetActiveTokensByFamilyIdAsync(Guid familyId, DateTimeOffset nowUtc, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<RefreshToken>>(Tokens.Where(token => token.FamilyId == familyId && token.IsActive(nowUtc)).ToList());

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class DeterministicRefreshTokenGenerator : IRefreshTokenGenerator
    {
        private int counter;

        public string GenerateToken() => $"token-{++counter}";

        public string HashToken(string token) => $"hash-{token}";
    }

    private sealed class FakeAccessTokenGenerator : IAccessTokenGenerator
    {
        public AccessToken Generate(User user, DateTimeOffset nowUtc) => new("access-token", nowUtc.AddMinutes(15));
    }
}
