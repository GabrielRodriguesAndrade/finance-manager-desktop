using FinanceManager.Infrastructure;
using FinanceManager.Infrastructure.Authentication;
using FinanceManager.Application.Authentication;
using FinanceManager.Application.Categories;
using FinanceManager.Application.Incomes;
using FinanceManager.Application.Expenses;
using FinanceManager.Application.Dashboard;
using FinanceManager.Application.CreditCards;
using FinanceManager.Application.Invoices;
using FinanceManager.Application.Goals;
using FinanceManager.Application.Recurring;
using FinanceManager.API.Authentication;
using FinanceManager.API.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using System.Threading.RateLimiting;
using System.Text;

FinanceManagerHost.Build(args).Run();

public static class FinanceManagerHost
{
    public static WebApplication Build(string[] args, DesktopHostOptions? desktop = null)
    {
        var builder = desktop is null
            ? WebApplication.CreateBuilder(args)
            : WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ApplicationName = typeof(Program).Assembly.GetName().Name,
                ContentRootPath = AppContext.BaseDirectory,
                EnvironmentName = "Desktop",
                Args = []
            });

        if (desktop is not null)
        {
            builder.Configuration.Sources.Clear();
            builder.Configuration.AddInMemoryCollection();
            builder.WebHost.UseKestrelCore().ConfigureKestrel(options =>
                options.Listen(System.Net.IPAddress.Loopback, 0));
            builder.Configuration["ConnectionStrings:FinanceManagerDatabase"] = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
            {
                DataSource = desktop.DatabasePath,
                ForeignKeys = true
            }.ToString();
            builder.Configuration["Jwt:Issuer"] = "FinanceManager.Desktop";
            builder.Configuration["Jwt:Audience"] = "FinanceManager.Desktop";
            builder.Configuration["Jwt:SigningKey"] = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
            builder.Configuration["RefreshTokens:LifetimeDays"] = "30";
            builder.Configuration["PasswordReset:LifetimeMinutes"] = "30";
            builder.Logging.ClearProviders();
        }

        var connectionString = builder.Configuration.GetConnectionString("FinanceManagerDatabase");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The FinanceManagerDatabase connection string must be configured.");
        }
        var issuer = builder.Configuration["Jwt:Issuer"] ?? throw new InvalidOperationException("Jwt issuer must be configured.");
        var audience = builder.Configuration["Jwt:Audience"] ?? throw new InvalidOperationException("Jwt audience must be configured.");
        var signingKey = builder.Configuration["Jwt:SigningKey"] ?? throw new InvalidOperationException("Jwt signing key must be configured.");
        if (Encoding.UTF8.GetByteCount(signingKey) < 32) throw new InvalidOperationException("Jwt signing key must contain at least 256 bits.");
        var jwtOptions = new JwtTokenOptions(issuer, audience, signingKey, TimeSpan.FromMinutes(15));
        var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        if (desktop is null && (allowedOrigins.Length == 0 || allowedOrigins.Any(string.IsNullOrWhiteSpace))) throw new InvalidOperationException("At least one explicit CORS origin must be configured.");
        var refreshTokenLifetimeDays = builder.Configuration.GetValue<int?>("RefreshTokens:LifetimeDays") ?? throw new InvalidOperationException("Refresh token lifetime must be configured.");
        if (refreshTokenLifetimeDays is < 1 or > 31) throw new InvalidOperationException("Refresh token lifetime must be between 1 and 31 days.");
        var passwordResetLifetimeMinutes = builder.Configuration.GetValue<int?>("PasswordReset:LifetimeMinutes") ?? throw new InvalidOperationException("Password reset lifetime must be configured.");
        if (passwordResetLifetimeMinutes is < 5 or > 60) throw new InvalidOperationException("Password reset lifetime must be between 5 and 60 minutes.");
        var clientSecurityOptions = new ClientSecurityOptions(allowedOrigins.ToHashSet(StringComparer.Ordinal), TimeSpan.FromDays(refreshTokenLifetimeDays), TimeSpan.FromMinutes(passwordResetLifetimeMinutes), desktop is not null);

        builder.Services.AddControllers();
        builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>(desktop is null ? "postgresql" : "sqlite", tags: ["ready"]);
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        builder.Services.AddInfrastructure(connectionString, jwtOptions, useSqlite: desktop is not null);
        builder.Services.AddScoped<RegisterUserService>();
        builder.Services.AddScoped<LoginService>();
        builder.Services.AddScoped<RefreshTokenService>();
        builder.Services.AddScoped<PasswordRecoveryService>();
        if (builder.Environment.IsProduction())
        {
            var emailOptions = PasswordResetEmailOptions.FromConfiguration(builder.Configuration);
            builder.Services.AddSingleton(emailOptions);
            builder.Services.AddSingleton<IPasswordResetEmailSender, SmtpPasswordResetEmailSender>();
        }
        else
        {
            builder.Services.AddSingleton<IPasswordResetEmailSender, DevelopmentPasswordResetEmailSender>();
        }
        builder.Services.AddScoped<IncomeService>();
        builder.Services.AddScoped<CategoryService>();
        builder.Services.AddScoped<ExpenseService>();
        builder.Services.AddScoped<DashboardService>();
        builder.Services.AddScoped<CreditCardService>();
        builder.Services.AddScoped<InvoiceService>();
        builder.Services.AddScoped<FinancialGoalService>();
        builder.Services.AddScoped<RecurringTransactionService>();
        builder.Services.AddSingleton(clientSecurityOptions);
        builder.Services.AddCors(options => options.AddPolicy("web-client", policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = static (context, _) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                return ValueTask.CompletedTask;
            };
            options.AddPolicy("auth-registration", context => RateLimitPartition.GetFixedWindowLimiter(GetClientAddress(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
            options.AddPolicy("auth-recovery", context => RateLimitPartition.GetFixedWindowLimiter(GetClientAddress(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(15), QueueLimit = 0 }));
            options.AddPolicy("auth-login", context => RateLimitPartition.GetFixedWindowLimiter(GetClientAddress(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.AddPolicy("auth-session", context => RateLimitPartition.GetFixedWindowLimiter(GetClientAddress(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters { ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = true, ValidAudience = audience, ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), ValidateLifetime = true, ClockSkew = TimeSpan.Zero };
        });
        builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        var app = builder.Build();

        app.UseExceptionHandler();
        if (desktop is null)
            app.UseCors("web-client");
        else
            DesktopHosting.Configure(app, desktop);
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapHealthChecks("/health").AllowAnonymous();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        app.MapControllers();
        return app;
    }

    private static string GetClientAddress(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}

public partial class Program;
