using FinanceManager.Domain.Entities;

namespace FinanceManager.Application.Authentication;

public sealed record RegisterUserCommand(string Email, string Password);

public enum RegistrationResult
{
    Succeeded = 1,
    EmailAlreadyRegistered = 2
}

public interface IUserRegistrationStore
{
    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken);

    Task AddAsync(User user, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IPasswordHasher
{
    string HashPassword(string password);

    bool VerifyPassword(User user, string password);
}

public interface IUserAuthenticationStore
{
    Task<User?> FindByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken);
}

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAtUtc);

public interface IAccessTokenGenerator
{
    AccessToken Generate(User user, DateTimeOffset nowUtc);
}

public sealed record LoginCommand(string Email, string Password);

public sealed record LoginResult(User User);

public sealed class LoginService(IUserAuthenticationStore userStore, IPasswordHasher passwordHasher)
{
    public async Task<LoginResult?> LoginAsync(LoginCommand command, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (string.IsNullOrWhiteSpace(command.Email) || string.IsNullOrWhiteSpace(command.Password)) return null;
        var user = await userStore.FindByNormalizedEmailAsync(command.Email.Trim().ToUpperInvariant(), cancellationToken);
        return user is { IsActive: true } && passwordHasher.VerifyPassword(user, command.Password)
            ? new LoginResult(user)
            : null;
    }
}

public sealed class RegisterUserService(IUserRegistrationStore userStore, IPasswordHasher passwordHasher)
{
    public async Task<RegistrationResult> RegisterAsync(RegisterUserCommand command, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        Validate(command);

        var normalizedEmail = command.Email.Trim().ToUpperInvariant();
        if (await userStore.EmailExistsAsync(normalizedEmail, cancellationToken))
        {
            return RegistrationResult.EmailAlreadyRegistered;
        }

        var user = new User(command.Email, passwordHasher.HashPassword(command.Password), nowUtc);
        await userStore.AddAsync(user, cancellationToken);
        await userStore.SaveChangesAsync(cancellationToken);
        return RegistrationResult.Succeeded;
    }

    private static void Validate(RegisterUserCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Email) || command.Email.Length > 254 || !command.Email.Contains('@', StringComparison.Ordinal))
        {
            throw new ArgumentException("Email is invalid.", nameof(command));
        }

        PasswordPolicy.Validate(command.Password, nameof(command));
    }
}

public static class PasswordPolicy
{
    public static void Validate(string password, string parameterName)
    {
        if (string.IsNullOrEmpty(password) || password.Length is < 12 or > 128 ||
            !password.Any(char.IsUpper) || !password.Any(char.IsDigit))
        {
            throw new ArgumentException("Password does not meet the security requirements.", parameterName);
        }
    }
}
