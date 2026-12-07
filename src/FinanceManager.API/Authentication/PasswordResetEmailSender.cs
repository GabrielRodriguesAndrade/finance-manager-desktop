using System.Net;
using System.Net.Mail;
using System.Text;

namespace FinanceManager.API.Authentication;

public interface IPasswordResetEmailSender
{
    Task SendAsync(string recipient, string token, CancellationToken cancellationToken);
}

public sealed record PasswordResetEmailOptions(
    string Host,
    int Port,
    bool UseSsl,
    string? UserName,
    string? Password,
    string FromAddress,
    string FromName,
    Uri ResetUrl)
{
    public static PasswordResetEmailOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection("Email");
        var host = section["Host"] ?? throw new InvalidOperationException("Email host must be configured in production.");
        var port = section.GetValue<int?>("Port") ?? throw new InvalidOperationException("Email port must be configured in production.");
        var fromAddress = section["FromAddress"] ?? throw new InvalidOperationException("Email sender address must be configured in production.");
        var fromName = section["FromName"] ?? "Finance Manager";
        var resetUrlValue = section["ResetUrl"] ?? throw new InvalidOperationException("Password reset URL must be configured in production.");
        if (!Uri.TryCreate(resetUrlValue, UriKind.Absolute, out var resetUrl) || resetUrl.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Password reset URL must be an absolute HTTPS URL in production.");
        if (port is < 1 or > 65535) throw new InvalidOperationException("Email port is invalid.");

        var userName = section["UserName"];
        var password = section["Password"];
        if (string.IsNullOrWhiteSpace(userName) != string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Email username and password must be configured together.");

        return new PasswordResetEmailOptions(host, port, section.GetValue("UseSsl", true), userName, password, fromAddress, fromName, resetUrl);
    }
}

public sealed class SmtpPasswordResetEmailSender(PasswordResetEmailOptions options) : IPasswordResetEmailSender
{
    public async Task SendAsync(string recipient, string token, CancellationToken cancellationToken)
    {
        var builder = new UriBuilder(options.ResetUrl)
        {
            Fragment = $"token={Uri.EscapeDataString(token)}"
        };

        using var message = new MailMessage
        {
            From = new MailAddress(options.FromAddress, options.FromName, Encoding.UTF8),
            Subject = "Redefinição de senha — Finance Manager",
            Body = $"Recebemos uma solicitação para redefinir sua senha.\n\nAbra o link abaixo para continuar:\n{builder.Uri}\n\nSe você não fez esta solicitação, ignore esta mensagem. O link expira em breve.",
            BodyEncoding = Encoding.UTF8,
            SubjectEncoding = Encoding.UTF8,
            IsBodyHtml = false
        };
        message.To.Add(new MailAddress(recipient));

        using var client = new SmtpClient(options.Host, options.Port)
        {
            EnableSsl = options.UseSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = string.IsNullOrWhiteSpace(options.UserName)
                ? null
                : new NetworkCredential(options.UserName, options.Password)
        };
        await client.SendMailAsync(message, cancellationToken);
    }
}

public sealed class DevelopmentPasswordResetEmailSender : IPasswordResetEmailSender
{
    public Task SendAsync(string recipient, string token, CancellationToken cancellationToken) => Task.CompletedTask;
}
