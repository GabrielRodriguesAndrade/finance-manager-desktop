namespace FinanceManager.API.Authentication;

public sealed record ClientSecurityOptions(IReadOnlySet<string> AllowedOrigins, TimeSpan RefreshTokenLifetime, TimeSpan PasswordResetLifetime, bool IsDesktop = false)
{
    public bool IsAllowedOrigin(string? origin) => !string.IsNullOrWhiteSpace(origin) && AllowedOrigins.Contains(origin);
}
