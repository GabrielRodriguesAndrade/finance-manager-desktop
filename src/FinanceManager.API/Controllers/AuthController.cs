using FinanceManager.Application.Authentication;
using FinanceManager.API.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FinanceManager.API.Controllers;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public sealed class AuthController(
    RegisterUserService registerUserService,
    LoginService loginService,
    RefreshTokenService refreshTokenService,
    PasswordRecoveryService passwordRecoveryService,
    IPasswordResetEmailSender passwordResetEmailSender,
    ClientSecurityOptions clientSecurityOptions,
    IWebHostEnvironment environment,
    ILogger<AuthController> logger) : ControllerBase
{
    [HttpPost("register")]
    [EnableRateLimiting("auth-registration")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await registerUserService.RegisterAsync(
                new RegisterUserCommand(request.Email, request.Password),
                DateTimeOffset.UtcNow,
                cancellationToken);

            if (result is RegistrationResult.EmailAlreadyRegistered)
            {
                return Conflict(new ProblemDetails { Title = "Email already registered.", Status = StatusCodes.Status409Conflict });
            }

            return Accepted();
        }
        catch (ArgumentException)
        {
            return BadRequest(new ProblemDetails { Title = "Invalid registration data.", Status = StatusCodes.Status400BadRequest });
        }
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth-login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var login = await loginService.LoginAsync(new LoginCommand(request.Email, request.Password), DateTimeOffset.UtcNow, cancellationToken);
        if (login is null)
        {
            return Unauthorized();
        }

        var session = await refreshTokenService.CreateAsync(login.User, DateTimeOffset.UtcNow, clientSecurityOptions.RefreshTokenLifetime, cancellationToken);
        WriteRefreshTokenCookie(session.RefreshToken);
        return Ok(new LoginResponse(session.AccessToken.Value, session.AccessToken.ExpiresAtUtc));
    }

    [HttpPost("forgot-password")]
    [EnableRateLimiting("auth-recovery")]
    [ProducesResponseType<PasswordResetRequestedResponse>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        var token = await passwordRecoveryService.RequestAsync(
            request.Email,
            DateTimeOffset.UtcNow,
            clientSecurityOptions.PasswordResetLifetime,
            cancellationToken);

        if (!environment.IsDevelopment() && token is not null)
        {
            try
            {
                await passwordResetEmailSender.SendAsync(request.Email.Trim(), token, cancellationToken);
            }
            catch (Exception exception)
            {
                // Keep the public response indistinguishable for existing and unknown accounts.
                logger.LogError(exception, "Password reset email delivery failed.");
            }
        }

        // Never reveal whether an account exists. The token is returned only for the local development workflow.
        return Accepted(new PasswordResetRequestedResponse(environment.IsDevelopment() ? token : null));
    }

    [HttpPost("reset-password")]
    [EnableRateLimiting("auth-session")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await passwordRecoveryService.ResetAsync(request.Token, request.NewPassword, DateTimeOffset.UtcNow, cancellationToken)
                ? NoContent()
                : BadRequest(new ProblemDetails { Title = "Invalid or expired password reset token.", Status = StatusCodes.Status400BadRequest });
        }
        catch (ArgumentException)
        {
            return BadRequest(new ProblemDetails { Title = "Invalid password reset data.", Status = StatusCodes.Status400BadRequest });
        }
    }

    [HttpPost("refresh")]
    [EnableRateLimiting("auth-session")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        if (!IsAllowedSessionOrigin())
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        if (!Request.Cookies.TryGetValue("refresh_token", out var refreshToken))
        {
            return Unauthorized();
        }

        var session = await refreshTokenService.RotateAsync(refreshToken, DateTimeOffset.UtcNow, clientSecurityOptions.RefreshTokenLifetime, cancellationToken);
        if (session is null)
        {
            DeleteRefreshTokenCookie();
            return Unauthorized();
        }

        WriteRefreshTokenCookie(session.RefreshToken);
        return Ok(new LoginResponse(session.AccessToken.Value, session.AccessToken.ExpiresAtUtc));
    }

    [HttpPost("logout")]
    [EnableRateLimiting("auth-session")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (!IsAllowedSessionOrigin())
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        if (Request.Cookies.TryGetValue("refresh_token", out var refreshToken))
        {
            await refreshTokenService.RevokeAsync(refreshToken, DateTimeOffset.UtcNow, cancellationToken);
        }

        DeleteRefreshTokenCookie();
        return NoContent();
    }

    private void WriteRefreshTokenCookie(string refreshToken)
    {
        Response.Cookies.Append("refresh_token", refreshToken, CreateCookieOptions());
    }

    private bool IsAllowedSessionOrigin() => clientSecurityOptions.IsDesktop
        ? Request.Headers.Origin == $"http://{Request.Host}"
        : clientSecurityOptions.IsAllowedOrigin(Request.Headers.Origin);

    private void DeleteRefreshTokenCookie()
    {
        Response.Cookies.Delete("refresh_token", new CookieOptions { Path = "/api/auth", Secure = UseSecureCookie, HttpOnly = true, SameSite = SameSiteMode.Strict });
    }

    private bool UseSecureCookie => !environment.IsDevelopment() && !clientSecurityOptions.IsDesktop;

    private CookieOptions CreateCookieOptions() => new()
    {
        HttpOnly = true,
        Secure = UseSecureCookie,
        SameSite = SameSiteMode.Strict,
        Path = "/api/auth",
        MaxAge = clientSecurityOptions.RefreshTokenLifetime,
        IsEssential = true
    };
}

public sealed record RegisterRequest(string Email, string Password);

public sealed record LoginRequest(string Email, string Password);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Token, string NewPassword);

public sealed record PasswordResetRequestedResponse(string? DevelopmentResetToken);

public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAtUtc);
