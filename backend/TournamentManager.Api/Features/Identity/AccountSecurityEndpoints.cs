using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using TournamentManager.Application.Features.Identity;
using TournamentManager.Application.Features.Clients;
using TournamentManager.Api.Features.Clients;
using TournamentManager.Api.Features.System;

namespace TournamentManager.Api.Features.Identity;

public static class AccountSecurityEndpoints
{
    public static bool GoogleEnabled(IConfiguration config) =>
        !string.IsNullOrWhiteSpace(config["Authentication:Google:ClientId"]) &&
        !string.IsNullOrWhiteSpace(config["Authentication:Google:ClientSecret"]);

    public static void Configure(WebApplicationBuilder builder)
    {
        var origin = builder.Configuration["Accounts:PublicBaseUrl"] ?? "http://localhost:5173";
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || !string.IsNullOrEmpty(uri.UserInfo) ||
            uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) ||
            (uri.Scheme != "https" && !(builder.Environment.IsDevelopment() && uri.Scheme == "http" && uri.IsLoopback)))
            throw new InvalidOperationException("Accounts:PublicBaseUrl debe ser un origen HTTPS; HTTP solo en loopback Development.");
        builder.Services.AddAuthentication().AddCookie(IdentityConstants.ExternalScheme, options =>
        {
            options.Cookie.Name = "TournamentManager.External";
            options.Cookie.HttpOnly = true; options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
            options.Events.OnSigningIn = context =>
            {
                ClientEndpoints.Bind(context.Principal!, context.HttpContext.RequestServices.GetRequiredService<CurrentClient>());
                return Task.CompletedTask;
            };
            options.Events.OnValidatePrincipal = context =>
            {
                if (!ClientEndpoints.Matches(context.Principal, context.HttpContext.RequestServices.GetRequiredService<CurrentClient>()))
                    context.RejectPrincipal();
                return Task.CompletedTask;
            };
        });
        if (!GoogleEnabled(builder.Configuration)) return;
        builder.Services.AddAuthentication().AddGoogle(options =>
        {
            options.ClientId = builder.Configuration["Authentication:Google:ClientId"]!;
            options.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"]!;
            options.SignInScheme = IdentityConstants.ExternalScheme;
            options.CallbackPath = "/api/auth/google/callback";
            options.UsePkce = true; options.SaveTokens = false;
            options.ClaimActions.MapJsonKey("google-email-verified", "verified_email", ClaimValueTypes.Boolean);
            options.Events.OnRemoteFailure = context =>
            {
                context.HandleResponse();
                var destination = context.HttpContext.RequestServices.GetRequiredService<CurrentClient>().Scope.Origin;
                context.Response.Redirect(destination.TrimEnd('/') + "/#account-google-error");
                return Task.CompletedTask;
            };
        });
    }

    // Finish the generic response before looking up the address or waiting for the mail provider.
    // OnCompleted runs before the request scope (including the selected client) is disposed.
    private static IResult RequestEmail(HttpContext context, IAccountRecovery recovery, string? email, bool reset)
    {
        context.Response.OnCompleted(async () =>
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            try { await recovery.RequestAsync(email, reset, timeout.Token); }
            catch (Exception ex)
            {
                context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("AccountEmail")
                    .LogError("No se pudo procesar el correo de cuenta. Tipo {Type}, referencia {TraceId}",
                        ex.GetType().Name, context.TraceIdentifier);
            }
        });
        return Results.NoContent();
    }

    public static IEndpointRouteBuilder MapAccountSecurityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth").WithTags("Account security").AddEndpointFilter<CsrfFilter>()
            .AddEndpointFilter(async (context, next) =>
            {
                context.HttpContext.Response.Headers.CacheControl = "no-store";
                context.HttpContext.Response.Headers["Referrer-Policy"] = "no-referrer";
                if (context.HttpContext.RequestServices.GetService<PrivatePages>() is { } pages)
                {
                    var email = context.Arguments.FirstOrDefault() switch
                    {
                        EmailRequest request => request.Email,
                        EmailToken confirmation => confirmation.Email,
                        ResetAccountPassword reset => reset.Email,
                        _ => null
                    };
                    if (!pages.Invited(email))
                        return context.Arguments.FirstOrDefault() is EmailRequest ? Results.NoContent() : InvalidLink();
                }
                return await next(context);
            });
        group.MapGet("/providers", (IConfiguration config) => Results.Ok(new { google = GoogleEnabled(config) }));
        group.MapPost("/confirmation", async (EmailRequest command, IAccountRecovery recovery,
            RegisterAccountHandler registration, HttpContext context, CancellationToken ct) =>
        {
            if (context.RequestServices.GetService<PrivatePages>()?.IsInvitedOrganizer(command.Email) == true)
            {
                // Only the mailbox holder can establish a usable password after confirmation.
                var password = Convert.ToHexString(global::System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)) + "a1!";
                var result = await registration.HandleAsync(new(command.Email, password, "Jugador"), ct);
                if (result.Succeeded) return Results.NoContent();
                if (!result.Conflict) return Results.Problem(statusCode: 503, title: "No se pudo preparar la cuenta.");
            }
            return RequestEmail(context, recovery, command.Email, false);
        }).RequireRateLimiting("email");
        group.MapPost("/recovery", (EmailRequest command, IAccountRecovery recovery, HttpContext context) =>
            RequestEmail(context, recovery, command.Email, true)).RequireRateLimiting("email");
        group.MapPost("/activate", async (ResetAccountPassword command, IAccountRecovery recovery,
            HttpContext context, CancellationToken ct) =>
            context.RequestServices.GetService<PrivatePages>()?.Invited(command.Email) == true &&
            await recovery.ActivateAsync(command, ct) ? Results.NoContent() : InvalidLink()).RequireRateLimiting("accounts");
        group.MapPost("/confirm-email", async (EmailToken command, IAccountRecovery recovery, CancellationToken ct) =>
            await recovery.ConfirmAsync(command.Email, command.Token, ct) ? Results.NoContent() : InvalidLink()).RequireRateLimiting("accounts");
        group.MapPost("/reset-password", async (ResetAccountPassword command, IAccountRecovery recovery, CancellationToken ct) =>
            await recovery.ResetAsync(command.Email, command.Token, command.Password, ct) ? Results.NoContent() : InvalidLink()).RequireRateLimiting("accounts");
        group.MapGet("/methods", async (ICurrentAccount current, IExternalAccounts accounts, CancellationToken ct) =>
            Results.Ok(await accounts.MethodsAsync(current.AccountId!.Value, ct))).RequireAuthorization();
        group.MapPost("/google/unlink", async (ICurrentAccount current, IExternalAccounts accounts, HttpContext context, CancellationToken ct) =>
        {
            if (!await accounts.UnlinkGoogleAsync(current.AccountId!.Value, ct))
                return Results.Conflict(new { message = "Necesitás una contraseña local antes de desvincular Google. Podés establecerla mediante recuperación por email." });
            await context.SignOutAsync(IdentityConstants.ApplicationScheme);
            return Results.NoContent();
        }).RequireAuthorization();
        group.MapPost("/google/start", async (HttpContext context, IConfiguration config, ICurrentAccount current) =>
        {
            if (!GoogleEnabled(config)) return Results.NotFound();
            var link = context.Request.Query["link"] == "true";
            if (link && current.AccountId is null) return Results.Unauthorized();
            await context.SignOutAsync(IdentityConstants.ExternalScheme);
            var properties = new AuthenticationProperties { RedirectUri = "/api/auth/google/complete" };
            properties.Items["flow"] = link ? "link" : "login";
            properties.Items["client"] = context.RequestServices.GetRequiredService<CurrentClient>().Scope.Id.ToString();
            if (link)
            {
                properties.Items["owner"] = current.AccountId!.Value.ToString();
                properties.Items["stamp"] = context.User.FindFirstValue("session-version");
            }
            return Results.Challenge(properties, ["Google"]);
        }).RequireRateLimiting("accounts");
        group.MapGet("/google/complete", async (HttpContext context, IConfiguration config, IExternalAccounts accounts, ICurrentAccount current, CancellationToken ct) =>
        {
            var client = context.RequestServices.GetRequiredService<CurrentClient>();
            var destination = client.Scope.Origin.TrimEnd('/') + "/";
            var ticket = await context.AuthenticateAsync(IdentityConstants.ExternalScheme);
            await context.SignOutAsync(IdentityConstants.ExternalScheme);
            if (!ticket.Succeeded || ticket.Principal is null || ticket.Properties is null ||
                !ticket.Properties.Items.TryGetValue("flow", out var flow) || flow is not ("login" or "link") ||
                !ticket.Properties.Items.TryGetValue("client", out var ticketClient) || ticketClient != client.Scope.Id.ToString())
                return Results.Redirect(destination + "#account-google-error");
            Guid? owner = null;
            if (flow == "link")
            {
                if (!ticket.Properties.Items.TryGetValue("owner", out var ownerText) || !Guid.TryParse(ownerText, out var parsed) ||
                    current.AccountId != parsed || !ticket.Properties.Items.TryGetValue("stamp", out var stamp) ||
                    stamp != context.User.FindFirstValue("session-version"))
                    return Results.Redirect(destination + "#account-google-error");
                owner = parsed;
            }
            var principal = ticket.Principal;
            var account = await accounts.GoogleAsync(principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "",
                principal.FindFirstValue(ClaimTypes.Email) ?? "", bool.TryParse(principal.FindFirstValue("google-email-verified"), out var verified) && verified,
                principal.FindFirstValue(ClaimTypes.Name), owner, ct);
            if (account is null) return Results.Redirect(destination + "#account-google-error");
            var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, account.Id.ToString()), new("session-version", account.SecurityStamp) };
            if (account.CanManageCatalog) claims.Add(new(ClaimTypes.Role, "CatalogAdmin"));
            if (account.CanOrganizeTournaments) claims.Add(new(ClaimTypes.Role, "TournamentOrganizer"));
            await context.SignInAsync(IdentityConstants.ApplicationScheme,
                new ClaimsPrincipal(new ClaimsIdentity(claims, IdentityConstants.ApplicationScheme)), new AuthenticationProperties { IsPersistent = false });
            return Results.Redirect(destination + "#account-google-success");
        });
        return endpoints;
    }
    private static IResult InvalidLink() => Results.BadRequest(new { message = "Enlace inválido, vencido o ya utilizado. La contraseña debe tener entre 12 y 128 caracteres." });
}
