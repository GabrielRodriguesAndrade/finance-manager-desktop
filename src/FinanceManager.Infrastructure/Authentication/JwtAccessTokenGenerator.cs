using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FinanceManager.Application.Authentication;
using FinanceManager.Domain.Entities;
using Microsoft.IdentityModel.Tokens;

namespace FinanceManager.Infrastructure.Authentication;

public sealed record JwtTokenOptions(string Issuer, string Audience, string SigningKey, TimeSpan AccessTokenLifetime);

public sealed class JwtAccessTokenGenerator(JwtTokenOptions options) : IAccessTokenGenerator
{
    public AccessToken Generate(User user, DateTimeOffset nowUtc)
    {
        var expiresAtUtc = nowUtc.Add(options.AccessTokenLifetime);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            options.Issuer,
            options.Audience,
            [new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()), new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()), new Claim(JwtRegisteredClaimNames.Iat, nowUtc.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)],
            nowUtc.UtcDateTime,
            expiresAtUtc.UtcDateTime,
            credentials);
        return new AccessToken(new JwtSecurityTokenHandler().WriteToken(token), expiresAtUtc);
    }
}
