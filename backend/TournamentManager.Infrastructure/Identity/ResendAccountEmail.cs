using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using TournamentManager.Application.Features.Identity;

namespace TournamentManager.Infrastructure.Identity;

internal sealed class ResendAccountEmail(IHttpClientFactory clients, IConfiguration config, BetaInvitations invitations) : IAccountEmail
{
    public async Task SendAsync(string email, string subject, string body, CancellationToken ct)
    {
        var recipient = invitations.Recipient(email);
        var key = config["Accounts:Resend:ApiKey"];
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(recipient) ||
            !string.Equals(email.Trim(), recipient, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Falta configuración de Resend o el destinatario no está habilitado.");

        using var client = clients.CreateClient("AccountResend");
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails")
        {
            Content = JsonContent.Create(new
            {
                from = invitations.CustomDomain ? "Bestto Friendo <noreply@besttofriendo.com>" : "Bestto Friendo <onboarding@resend.dev>",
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
