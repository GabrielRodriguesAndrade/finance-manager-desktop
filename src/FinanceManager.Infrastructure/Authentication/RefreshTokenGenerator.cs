using System.Security.Cryptography;
using FinanceManager.Application.Authentication;

namespace FinanceManager.Infrastructure.Authentication;

public sealed class RefreshTokenGenerator : IRefreshTokenGenerator, IPasswordResetTokenGenerator
{
    public string GenerateToken()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
    }

    public string HashToken(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
    }
}
