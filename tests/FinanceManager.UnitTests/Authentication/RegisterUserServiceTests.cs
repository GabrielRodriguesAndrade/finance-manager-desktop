using FinanceManager.Application.Authentication;
using FinanceManager.Domain.Entities;

namespace FinanceManager.UnitTests.Authentication;

public sealed class RegisterUserServiceTests
{
    [Fact]
    public async Task RegisterAsync_DoesNotPersistDuplicateEmail()
    {
        var store = new FakeStore { Exists = true };
        var service = new RegisterUserService(store, new FakeHasher());

        var result = await service.RegisterAsync(new RegisterUserCommand("alice@example.com", "Secure!Pass123"), DateTimeOffset.UtcNow, CancellationToken.None);

        Assert.Equal(RegistrationResult.EmailAlreadyRegistered, result);
        Assert.Null(store.User);
    }

    [Fact]
    public async Task RegisterAsync_RejectsWeakPassword()
    {
        var service = new RegisterUserService(new FakeStore(), new FakeHasher());

        await Assert.ThrowsAsync<ArgumentException>(() => service.RegisterAsync(new RegisterUserCommand("alice@example.com", "weak"), DateTimeOffset.UtcNow, CancellationToken.None));
    }

    [Fact]
    public void PasswordPolicy_AcceptsUppercaseAndNumberWithoutLowercaseOrSymbol()
    {
        PasswordPolicy.Validate("ABCDEFGHIJK1", "password");
    }

    [Theory]
    [InlineData("abcdefghijk1")]
    [InlineData("Abcdefghijkl")]
    [InlineData("Abcdefghij1")]
    public void PasswordPolicy_RejectsMissingRequiredCriteria(string password)
    {
        Assert.Throws<ArgumentException>(() => PasswordPolicy.Validate(password, "password"));
    }

    private sealed class FakeStore : IUserRegistrationStore
    {
        public bool Exists { get; init; }
        public User? User { get; private set; }
        public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken) => Task.FromResult(Exists);
        public Task AddAsync(User user, CancellationToken cancellationToken) { User = user; return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FakeHasher : IPasswordHasher
    {
        public string HashPassword(string password) => "hash";
        public bool VerifyPassword(User user, string password) => true;
    }
}
