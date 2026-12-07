using FinanceManager.Application.Authentication;
using FinanceManager.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace FinanceManager.Infrastructure.Authentication;

public sealed class PasswordHasherAdapter : IPasswordHasher
{
    private readonly PasswordHasher<User> passwordHasher = new();

    public string HashPassword(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        return passwordHasher.HashPassword(null!, password);
    }

    public bool VerifyPassword(User user, string password)
    {
        ArgumentNullException.ThrowIfNull(user);
        return passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password) is not PasswordVerificationResult.Failed;
    }
}
