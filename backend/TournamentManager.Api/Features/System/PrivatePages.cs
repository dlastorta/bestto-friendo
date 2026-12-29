using System.Security.Cryptography;
using System.Text;
using TournamentManager.Api.Features.Finance;

namespace TournamentManager.Api.Features.System;

public sealed class PrivatePages(IConfiguration config, TournamentManager.Application.Features.Identity.BetaInvitations invitations)
{
    public static bool IsWorkspace(HttpRequest request) =>
        request.Path.StartsWithSegments("/api/games") ||
        request.Path.StartsWithSegments("/api/tournaments");

    private bool BetaRoute(HttpRequest request)
    {
        if (invitations.CustomDomain && (request.Path.StartsWithSegments("/api/decks") ||
            request.Path.StartsWithSegments("/api/registrations"))) return true;
        if (IsWorkspace(request))
        {
            var segments = request.Path.Value!.Split('/', StringSplitOptions.RemoveEmptyEntries);
            return !segments.Any(segment => (!invitations.CustomDomain && segment.Equals("registration-link", StringComparison.OrdinalIgnoreCase))
                || segment.Equals("publication", StringComparison.OrdinalIgnoreCase));
        }
        return (request.Method, request.Path.Value) switch
        {
            ("PUT", "/api/me") => true,
            ("POST", "/api/auth/confirmation" or "/api/auth/recovery" or
                "/api/auth/activate" or "/api/auth/confirm-email" or "/api/auth/reset-password") => true,
            _ => false
        };
    }

    public bool Invited(string? email) => invitations.Recipient(email) is not null;
    public bool IsInvitedOrganizer(string? email) => invitations.IsInvitedOrganizer(email);

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var request = context.Request;
        context.Response.Headers.CacheControl = "private, no-store";
        if (context.GetEndpoint()?.Metadata.GetMetadata<HealthEndpointMetadata>() is not null)
        {
            await next(context);
            return;
        }

        var secret = config["Deployment:PagesKey"];
        var origin = config["Accounts:PublicBaseUrl"];
        var supplied = request.Headers["X-Pages-Key"].ToString();
        request.Headers.Remove("X-Pages-Key");
        var write = request.Method is "POST" or "PUT";
        var allowed = (request.Method, request.Path.Value) switch
        {
            ("GET", "/api/me" or "/api/auth/csrf") => true,
            ("POST", "/api/auth/login" or "/api/auth/logout") => true,
            _ => config.GetValue<bool>("Deployment:OrganizerBeta") && (write || request.Method == "GET") && BetaRoute(request)
        };
        var receipt = context.GetEndpoint()?.Metadata.GetMetadata<ReceiptUploadMetadata>() is not null;
        if (write && (request.Headers.Origin.ToString() != origin || (!receipt && !request.HasJsonContentType())))
            allowed = false;
        if (!allowed || secret is not { Length: >= 32 } || string.IsNullOrWhiteSpace(secret) ||
            !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(supplied)) ||
            !Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != "https")
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        // Only Pages establishes this header, after the shared key has been verified.
        var address = request.Headers["X-Pages-Client-IP"];
        request.Headers.Remove("X-Pages-Client-IP");
        if (address.Count == 1 && global::System.Net.IPAddress.TryParse(address[0], out var ip))
            context.Connection.RemoteIpAddress = ip;

        // Render terminates TLS. Only an authenticated Pages request can select this fixed origin.
        request.Scheme = uri.Scheme;
        request.Host = HostString.FromUriComponent(uri);
        await next(context);
    }
}
