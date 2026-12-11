using TournamentManager.Application.Features.Games;
using TournamentManager.Domain.Games;
using TournamentManager.Api.Features.Identity;

namespace TournamentManager.Api.Features.Games;

public static class TaxonomyEndpoints
{
    public static IEndpointRouteBuilder MapTaxonomyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/public/metagame", async (Guid gameId, Guid? tournamentId, Guid? formatId, MetagameHandler handler, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(await handler.GetAsync(gameId, tournamentId, formatId, ct));
        }).AllowAnonymous().RequireRateLimiting("expensive");
        var group = endpoints.MapGroup("/api/games/{gameId:guid}/taxonomy").AddEndpointFilter<TaxonomyErrors>();
        group.MapGet("", async (Guid gameId, GameTaxonomyHandler handler, CancellationToken ct) => Results.Ok(await handler.ListAsync(gameId, ct)));
        group.MapPost("/formats", async (Guid gameId, CreateFormat command, GameTaxonomyHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.CreateFormatAsync(gameId, command, ct))).RequireAuthorization("ManageCatalog").AddEndpointFilter<CsrfFilter>();
        group.MapPost("/archetypes", async (Guid gameId, CreateArchetype command, GameTaxonomyHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.CreateArchetypeAsync(gameId, command, ct))).RequireAuthorization("ManageCatalog").AddEndpointFilter<CsrfFilter>();
        return endpoints;
    }
}
public sealed class TaxonomyErrors : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try { return await next(context); }
        catch (GameRuleViolationException e) { return Results.BadRequest(new { message = e.Message }); }
        catch (TaxonomyConflictException e) { return Results.Conflict(new { message = e.Message }); }
        catch (TaxonomyAccessDeniedException) { return Results.StatusCode(403); }
        catch (UnauthorizedAccessException) { return Results.Unauthorized(); }
    }
}
