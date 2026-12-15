using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using TournamentManager.Application.Features.Identity;

namespace TournamentManager.Infrastructure.Identity;

internal sealed class ResendAccountEmail(IHttpClientFactory clients, IConfiguration config) : IAccountEmail
{
    public async Task SendAsync(string email, string subject, string body, CancellationToken ct)
    {
        // The sandbox sender must only deliver to the invited mailbox, even outside the HTTP flow.
        var recipient = config["Deployment:InvitedEmail"]?.Trim();
        var key = config["Accounts:Resend:ApiKey"];
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(recipient) ||
            !string.Equals(email.Trim(), recipient, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Falta configuración de Resend o el destinatario no está habilitado.");

        using var client = clients.CreateClient("AccountResend");
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails")
        {
            Content = JsonContent.Create(new
            {
                from = "Bestto Friendo <onboarding@resend.dev>",
                to = new[] { recipient },
                subject,
                text = body
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException("Resend rechazó el envío.", null, response.StatusCode);
    }
}
