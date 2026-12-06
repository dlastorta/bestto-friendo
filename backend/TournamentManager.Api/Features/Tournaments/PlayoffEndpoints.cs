using TournamentManager.Api.Features.Identity;
using TournamentManager.Application.Features.Tournaments;

namespace TournamentManager.Api.Features.Tournaments;

public static class PlayoffEndpoints
{
    public static IEndpointRouteBuilder MapPlayoffEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/tournaments/{id:guid}/playoffs").WithTags("Playoffs")
            .RequireAuthorization("OrganizeTournaments")
            .AddEndpointFilter<TournamentErrorsFilter>().AddEndpointFilter<CsrfFilter>();
        group.MapGet("", async (Guid id, PlayoffsHandler handler, CancellationToken ct) =>
        {
            var view = await handler.GetAsync(id, ct);
            return view is null ? Results.NotFound() : Results.Ok(view);
        });
        foreach (var action in new[] { "generate", "start", "advance" })
            group.MapPost("/" + action, async (Guid id, PlayoffCommand command, PlayoffsHandler handler, CancellationToken ct) =>
            {
                var view = await handler.ExecuteAsync(id, action, command, null, ct);
                return view is null ? Results.NotFound() : Results.Ok(view);
            }).RequireRateLimiting("expensive");
        group.MapPost("/matches/{matchId:guid}/result", async (Guid id, Guid matchId, PlayoffCommand command, PlayoffsHandler handler, CancellationToken ct) =>
        {
            var view = await handler.ExecuteAsync(id, "result", command, matchId, ct);
            return view is null ? Results.NotFound() : Results.Ok(view);
        });
        return endpoints;
    }
}
