using TournamentManager.Api.Features.System;
using TournamentManager.Api.Features.Games;
using TournamentManager.Application.Features.Games.CreateGame;
using TournamentManager.Application.Features.Games.GetGame;
using TournamentManager.Application.Features.Games.ListGames;
using TournamentManager.Infrastructure;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using Microsoft.AspNetCore.DataProtection;
using TournamentManager.Api.Features.Identity;
using TournamentManager.Application.Features.Identity;
using TournamentManager.Application.Features.Decks;
using TournamentManager.Api.Features.Decks;
using TournamentManager.Api.Features.Tournaments;
using TournamentManager.Application.Features.Tournaments;
using TournamentManager.Api.Features.Clients;
using TournamentManager.Application.Features.Clients;

var builder = WebApplication.CreateBuilder(args);
var privatePages = builder.Environment.IsStaging() && builder.Configuration.GetValue<bool>("Deployment:PrivatePages");
if (privatePages) builder.Services.AddSingleton<PrivatePages>();
var organizerBeta = privatePages && builder.Configuration.GetValue<bool>("Deployment:OrganizerBeta");
if (organizerBeta)
{
    var keys = new DirectoryInfo(builder.Configuration["Deployment:KeyDirectory"] ?? "/etc/secrets");
    if (!File.Exists(Path.Combine(keys.FullName, "beta-key.xml")) ||
        builder.Configuration["Accounts:EmailProvider"] != "Resend" ||
        string.IsNullOrWhiteSpace(builder.Configuration["Accounts:Resend:ApiKey"]) ||
        string.IsNullOrWhiteSpace(builder.Configuration["Deployment:InvitedEmail"]))
        throw new InvalidOperationException("Falta configurar la clave persistente o el correo de la beta.");
    builder.Services.AddDataProtection().SetApplicationName("BesttoFriendo.OrganizerBeta")
        .PersistKeysToFileSystem(keys).DisableAutomaticKeyGeneration();
}

builder.Services.AddOpenApi();
builder.Services.AddScoped<IPlatformOperator, PlatformOperator>();
builder.Services.AddSingleton(new ClientRouteTable(TimeProvider.System));
builder.Services.AddScoped<ClientAdministration>();
builder.Services.AddScoped<TournamentManager.Application.Features.ThirdTime.ThirdTimeHandler>();
builder.Services.AddScoped<TournamentManager.Application.Features.Finance.FinanceHandler>();
builder.Services.AddScoped<TournamentManager.Application.Features.Games.GameTaxonomyHandler>();
builder.Services.AddScoped<TournamentManager.Application.Features.Games.MetagameHandler>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentAccount, CurrentAccount>();
builder.Services.AddScoped<RegisterAccountHandler>();
builder.Services.AddScoped<PlayerProfileHandler>();
builder.Services.AddScoped<DeckLibraryHandler>();
builder.Services.AddScoped<TournamentDraftsHandler>();
builder.Services.AddScoped<GuestRegistrationHandler>();
builder.Services.AddScoped<TournamentRegistrationsHandler>();
builder.Services.AddScoped<TournamentMatchesHandler>();
builder.Services.AddScoped<TournamentByesHandler>();
builder.Services.AddScoped<SwissRoundsHandler>();
builder.Services.AddScoped<PlayoffsHandler>();
builder.Services.AddScoped<TournamentLifecycleHandler>();
builder.Services.AddScoped<StandingsHandler>();
builder.Services.AddScoped<TournamentPublicationHandler>();
builder.Services.AddScoped<PublicTournamentHandler>();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddCookie(IdentityConstants.ApplicationScheme, options =>
    {
        options.Cookie.Name = privatePages ? "__Host-BFSession" : "TournamentManager.Session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = false;
        options.Events.OnSigningIn = context =>
        {
            ClientEndpoints.Bind(context.Principal!, context.HttpContext.RequestServices.GetRequiredService<CurrentClient>());
            return Task.CompletedTask;
        };
        options.Events.OnValidatePrincipal = async context =>
        {
            if (privatePages && !context.HttpContext.RequestServices.GetRequiredService<PrivatePages>()
                .Invited(context.Principal?.FindFirstValue("staging-invite")))
            { context.RejectPrincipal(); return; }
            if (!ClientEndpoints.Matches(context.Principal, context.HttpContext.RequestServices.GetRequiredService<CurrentClient>()))
            { context.RejectPrincipal(); return; }
            // Los health checks no usan identidad; una caída de cuentas no debe interceptarlos.
            if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<HealthEndpointMetadata>() is not null)
            {
                context.RejectPrincipal();
                return;
            }
            var accounts = context.HttpContext.RequestServices.GetRequiredService<IAccountAccess>();
            if (!Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            {
                context.RejectPrincipal();
                return;
            }
            var account = await accounts.FindAccountAsync(id, context.HttpContext.RequestAborted);
            if (account is null || context.Principal?.FindFirstValue("session-version") != account.SecurityStamp) { context.RejectPrincipal(); return; }
            var identity = (ClaimsIdentity)context.Principal!.Identity!;
            foreach (var role in identity.FindAll(ClaimTypes.Role).ToArray()) identity.RemoveClaim(role);
            // Only verified sessions on the staging tenant can use server-assigned invitations.
            var invitedOrganizer = organizerBeta && context.HttpContext.RequestServices.GetRequiredService<PrivatePages>()
                .IsInvitedOrganizer(identity.FindFirst("staging-invite")?.Value);
            if (account.CanManageCatalog || invitedOrganizer) identity.AddClaim(new Claim(ClaimTypes.Role, "CatalogAdmin"));
            if (account.CanOrganizeTournaments || invitedOrganizer) identity.AddClaim(new Claim(ClaimTypes.Role, "TournamentOrganizer"));
        };
        options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
        options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("ManageCatalog", policy => policy.RequireAuthenticatedUser().RequireRole("CatalogAdmin"));
    options.AddPolicy("OrganizeTournaments", policy => policy.RequireAuthenticatedUser().RequireRole("TournamentOrganizer"));
});
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    if (privatePages) options.Cookie.Name = "__Host-BFCsrf";
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
AbuseProtection.Configure(builder);
builder.Services.AddScoped<CreateGameHandler>();
builder.Services.AddScoped<TournamentManager.Application.Features.Games.EditGameHandler>();
builder.Services.AddScoped<ListGamesHandler>();
builder.Services.AddScoped<GetGameHandler>();
// La API es la composition root: referencia Infraestructura solo aquí para registrar dependencias.
builder.Services.AddInfrastructure(builder.Configuration);

AccountSecurityEndpoints.Configure(builder);
var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler(handler => handler.Run(context =>
    Results.Problem(statusCode: 500, title: "No se pudo completar la operación.",
        extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier })
        .ExecuteAsync(context)));
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        if (context.Response.StatusCode >= 500)
            context.Response.Headers["X-Request-Id"] = context.TraceIdentifier;
        return Task.CompletedTask;
    });
    await next();
});
app.UseRouting();
if (privatePages)
    app.Use(app.Services.GetRequiredService<PrivatePages>().InvokeAsync);
else if (app.Configuration.GetValue<bool>("Deployment:HealthOnly"))
{
    app.Use(async (context, next) =>
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<HealthEndpointMetadata>() is null)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        await next(context);
    });
    if (app.Environment.IsStaging() && app.Configuration.GetValue<bool>("Deployment:MigrateInitialDatabase"))
        app.Configuration.MigrateInitialDatabase();
}
app.Use((context, next) => app.Services.GetRequiredService<RequestAdmission>().InvokeAsync(context, next));
app.UseMiddleware<ClientResolution>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(TournamentManager.Api.Features.System.DevelopmentDocumentation.Configure);
}

app.UseAuthentication();
app.UseRateLimiter();
if (organizerBeta)
    app.Use(async (context, next) =>
    {
        if (PrivatePages.IsWorkspace(context.Request) && !context.User.IsInRole("TournamentOrganizer"))
        {
            context.Response.StatusCode = context.User.Identity?.IsAuthenticated == true ? 403 : 401;
            return;
        }
        await next(context);
    });
app.UseAuthorization();
app.MapIdentityEndpoints();
app.MapClientEndpoints();
TournamentManager.Api.Features.ThirdTime.ThirdTimeEndpoints.MapThirdTimeEndpoints(app);
TournamentManager.Api.Features.Finance.FinanceEndpoints.MapFinanceEndpoints(app);
app.MapAccountSecurityEndpoints();
app.MapSystemEndpoints();
app.MapGameEndpoints();
app.MapTaxonomyEndpoints();
app.MapDeckEndpoints();
app.MapTournamentEndpoints();
app.MapPlayoffEndpoints();
app.MapRegistrationEndpoints();
app.MapMatchEndpoints();
app.MapByeEndpoints();
app.MapSwissRoundEndpoints();
app.MapLifecycleEndpoints();
app.MapPublicationEndpoints();
app.MapGet("/api/tournaments/{id:guid}/standings", async (Guid id, StandingsHandler handler, CancellationToken ct) =>
{
    var result = await handler.GetAsync(id, ct);
    return result is null ? Results.NotFound() : Results.Ok(result);
}).RequireAuthorization().AddEndpointFilter<TournamentErrorsFilter>();

app.Run();

// Necesario para WebApplicationFactory en las pruebas de integración.
public partial class Program { }
