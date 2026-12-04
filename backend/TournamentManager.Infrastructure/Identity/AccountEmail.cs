using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using TournamentManager.Application.Features.Identity;

namespace TournamentManager.Infrastructure.Identity;

internal sealed class AccountEmail(IConfiguration config, IHostEnvironment environment) : IAccountEmail
{
    public async Task SendAsync(string email, string subject, string body, CancellationToken ct)
    {
        var host = config["Accounts:Smtp:Host"] ?? "localhost";
        var port = config.GetValue("Accounts:Smtp:Port", 1025);
        var tls = config.GetValue("Accounts:Smtp:StartTls", true);
        if (!tls && (!environment.IsDevelopment() || host is not ("localhost" or "127.0.0.1" or "::1")))
            throw new InvalidOperationException("SMTP sin TLS solo está permitido en loopback de desarrollo.");
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(config["Accounts:Smtp:From"] ?? "Bestto Friendo <no-reply@localhost.test>"));
        message.To.Add(MailboxAddress.Parse(email)); message.Subject = subject;
        message.Body = new TextPart("plain") { Text = body };
        using var client = new SmtpClient { Timeout = 10000 };
        await client.ConnectAsync(host, port, tls ? SecureSocketOptions.StartTls : SecureSocketOptions.None, ct);
        if (config["Accounts:Smtp:Username"] is { Length: > 0 } username)
            await client.AuthenticateAsync(username, config["Accounts:Smtp:Password"] ?? "", ct);
        await client.SendAsync(new SmtpSendRequest(message), ct);
        await client.DisconnectAsync(true, ct);
    }
}
