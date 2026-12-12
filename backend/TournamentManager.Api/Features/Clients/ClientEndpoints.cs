using System.Security.Claims;
using TournamentManager.Api.Features.Identity;
using TournamentManager.Api.Features.System;
using TournamentManager.Application.Features.Clients;
using TournamentManager.Application.Features.Identity;
using TournamentManager.Domain.Clients;

namespace TournamentManager.Api.Features.Clients;

public sealed class PlatformOperator(CurrentClient client, ICurrentAccount account, IConfiguration config) : IPlatformOperator
{
    public bool IsAuthorized => client.IsInitial && account.AccountId is { } id &&
        (config.GetSection("Platform:AdministratorAccountIds").Get<Guid[]>() ?? []).Contains(id);
}

/// <summary>
/// In-memory snapshot of every client host. Unknown hosts are answered from memory, so arbitrary
/// Host headers never reach the database; the registry is re-read at most once per interval
/// (single flight) or right after this instance creates a client. Other instances see a new
/// client within <see cref="RefreshInterval"/>.
/// </summary>
public sealed class ClientRouteTable(TimeProvider time)
{
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(1);
    private sealed record Snapshot(IReadOnlyDictionary<string, ClientScope> Routes, DateTimeOffset LoadedAt, long Generation);
    private readonly SemaphoreSlim refresh = new(1, 1);
    private Snapshot? snapshot;
    private long generation;

    public async Task<ClientScope?> FindAsync(string host, Func<IClientDirectory> directory, CancellationToken ct)
    {
        var current = Volatile.Read(ref snapshot);
        if (!IsFresh(current)) current = await RefreshAsync(directory, ct);
        return current!.Routes.GetValueOrDefault(host);
    }
    public void Invalidate() => Interlocked.Increment(ref generation);

    private bool IsFresh(Snapshot? value) => value is not null &&
        value.Generation == Interlocked.Read(ref generation) && time.GetUtcNow() - value.LoadedAt < RefreshInterval;
    private async Task<Snapshot> RefreshAsync(Func<IClientDirectory> directory, CancellationToken ct)
    {
        await refresh.WaitAsync(ct);
        try
        {
            var latest = Volatile.Read(ref snapshot);
            if (IsFresh(latest)) return latest!;
            // Captured before reading: an invalidation during the read leaves this snapshot stale.
            var loadedGeneration = Interlocked.Read(ref generation);
            var routes = await directory().ListRoutesAsync(ct);
            var loaded = new Snapshot(routes.ToDictionary(r => r.Host, r => r.Scope, StringComparer.OrdinalIgnoreCase),
                time.GetUtcNow(), loadedGeneration);
            Volatile.Write(ref snapshot, loaded);
            return loaded;
        }
        finally { refresh.Release(); }
    }
}

public sealed class ClientResolution(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, CurrentClient current, ClientRouteTable routes, IConfiguration config)
    {
        var origin = config["Accounts:PublicBaseUrl"] ?? "http://localhost:5173";
        // Probes usually address the instance by IP; health reports the platform database, without identity.
        if (context.GetEndpoint()?.Metadata.GetMetadata<HealthEndpointMetadata>() is not null)
        {
            current.Select(ClientScope.Initial(origin));
            await next(context);
            return;
        }
        var initialHost = new Uri(origin).IdnHost.ToLowerInvariant();
        var host = context.Request.Host.Host.Trim('[', ']').ToLowerInvariant();
        if (host == initialHost || (initialHost == "localhost" && host is "127.0.0.1" or "::1"))
            current.Select(ClientScope.Initial(origin));
        else
        {
            var selected = await routes.FindAsync(host, context.RequestServices.GetRequiredService<IClientDirectory>, context.RequestAborted);
            if (selected is null || selected.Id == Client.InitialId)
            { context.Response.StatusCode = 404; return; }
            current.Select(selected);
        }
        await next(context);
    }
}

public static class ClientEndpoints
{
    public const string ClientClaim = "client-id";
    public static bool Matches(ClaimsPrincipal? principal, CurrentClient current) =>
        principal?.FindFirstValue(ClientClaim) is { } claim ? claim == current.Scope.Id.ToString() : current.IsInitial;
    public static void Bind(ClaimsPrincipal principal, CurrentClient current)
    {
        var identity = (ClaimsIdentity)principal.Identity!;
        foreach (var claim in identity.FindAll(ClientClaim).ToArray()) identity.RemoveClaim(claim);
        identity.AddClaim(new(ClientClaim, current.Scope.Id.ToString()));
    }
    public static IEndpointRouteBuilder MapClientEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/client", async (HttpContext context, CurrentClient client, IPlatformOperator platform, IClientDirectory directory, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var details = await directory.FindAsync(client.Scope.Id, ct);
            return Results.Ok(new { client.Scope.Id, client.Scope.Name, financeEnabled = details?.FinanceEnabled ?? false,
                thirdTimeEnabled = details?.ThirdTimeEnabled ?? false, canManagePlatform = platform.IsAuthorized });
        }).RequireAuthorization();
        var group = app.MapGroup("/api/platform/clients").RequireAuthorization().AddEndpointFilter<CsrfFilter>()
            .AddEndpointFilter(async (context, next) =>
            {
                if (!context.HttpContext.RequestServices.GetRequiredService<IPlatformOperator>().IsAuthorized) return Results.StatusCode(403);
                context.HttpContext.Response.Headers.CacheControl = "no-store";
                try { return await next(context); }
                catch (ClientRuleException e) { return Results.BadRequest(new { message = e.Message }); }
                catch (ClientConflictException e) { return Results.Conflict(new { message = e.Message }); }
            });
        group.MapGet("", async (ClientAdministration handler, CancellationToken ct) => Results.Ok(await handler.ListAsync(ct)));
        group.MapPost("", async (CreateClient command, ClientAdministration handler, ClientRouteTable routes, CancellationToken ct) =>
        {
            var created = await handler.CreateAsync(command, ct);
            routes.Invalidate();
            return Results.Ok(created);
        });
        group.MapPut("/{id:guid}/finance", async (Guid id, SetFinanceModule command, ClientAdministration handler, CancellationToken ct) =>
            await handler.SetFinanceAsync(id, command, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        group.MapPut("/{id:guid}/third-time", async (Guid id, SetThirdTimeModule command, ClientAdministration handler, CancellationToken ct) =>
            await handler.SetThirdTimeAsync(id, command, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        return app;
    }
}
