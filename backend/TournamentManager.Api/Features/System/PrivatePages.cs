using System.Security.Cryptography;
using System.Text;
using TournamentManager.Api.Features.Finance;

namespace TournamentManager.Api.Features.System;

// Staging has a single tenant and a single invited, already verified account.
public sealed class PrivatePages(IConfiguration config)
{
    public static bool IsWorkspace(HttpRequest request) =>
        request.Path.StartsWithSegments("/api/games") ||
        request.Path.StartsWithSegments("/api/tournaments");

    private static bool BetaRoute(HttpRequest request)
    {
        if (IsWorkspace(request))
        {
            var segments = request.Path.Value!.Split('/', StringSplitOptions.RemoveEmptyEntries);
            return !segments.Any(segment => segment.Equals("registration-link", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("publication", StringComparison.OrdinalIgnoreCase));
        }
        return (request.Method, request.Path.Value) switch
        {
            ("PUT", "/api/me") => true,
            ("POST", "/api/auth/confirmation" or "/api/auth/recovery" or
                "/api/auth/confirm-email" or "/api/auth/reset-password") => true,
            _ => false
        };
    }

    public bool Invited(string? email) =>
        !string.IsNullOrWhiteSpace(email) &&
        string.Equals(config["Deployment:InvitedEmail"], email.Trim(), StringComparison.OrdinalIgnoreCase);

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

        // Render terminates TLS. Only an authenticated Pages request can select this fixed origin.
        request.Scheme = uri.Scheme;
        request.Host = HostString.FromUriComponent(uri);
        await next(context);
    }
}
