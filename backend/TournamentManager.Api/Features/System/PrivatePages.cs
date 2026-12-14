using System.Security.Cryptography;
using System.Text;

namespace TournamentManager.Api.Features.System;

// Staging has a single tenant and a single invited, already verified account.
public sealed class PrivatePages(IConfiguration config)
{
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
        var allowed = (request.Method, request.Path.Value) switch
        {
            ("GET", "/api/me" or "/api/auth/csrf") => true,
            ("POST", "/api/auth/login" or "/api/auth/logout") =>
                request.Headers.Origin.ToString() == origin && request.HasJsonContentType(),
            _ => false
        };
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
