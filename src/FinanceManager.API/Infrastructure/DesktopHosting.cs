using FinanceManager.Infrastructure.Persistence;
using Microsoft.Extensions.FileProviders;

namespace FinanceManager.API.Infrastructure;

public sealed record DesktopHostOptions(string DatabasePath, string WebRoot);

public static class DesktopHosting
{
    public static async Task InitializeDatabaseAsync(WebApplication app, CancellationToken cancellationToken = default)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<FinanceManagerDbContext>();
        await DesktopDatabase.InitializeAsync(database, cancellationToken);
    }

    internal static void Configure(WebApplication app, DesktopHostOptions options)
    {
        var files = new PhysicalFileProvider(options.WebRoot);
        var writes = new SemaphoreSlim(1, 1);
        app.Lifetime.ApplicationStopped.Register(files.Dispose);

        app.Use(async (context, next) =>
        {
            var request = context.Request;
            var expectedHost = $"127.0.0.1:{context.Connection.LocalPort}";
            if (!string.Equals(request.Host.Value, expectedHost, StringComparison.Ordinal))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            context.Response.Headers["Content-Security-Policy"] =
                "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; object-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'";
            context.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";

            if (request.Path.StartsWithSegments("/api"))
            {
                context.Response.Headers.CacheControl = "no-store";
                if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method)
                    && request.Headers.Origin != $"http://{expectedHost}")
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }

                if (request.Path.StartsWithSegments("/api/auth/forgot-password") ||
                    request.Path.StartsWithSegments("/api/auth/reset-password"))
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }
            }

            if (!request.Path.StartsWithSegments("/api") || HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
            {
                await next(context);
                return;
            }

            // A purchase checks the limit and saves several rows. Serialize desktop writes
            // so another purchase or a change to the invoice cannot intervene.
            await writes.WaitAsync(context.RequestAborted);
            try { await next(context); }
            finally { writes.Release(); }
        });

        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
        app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
    }
}
