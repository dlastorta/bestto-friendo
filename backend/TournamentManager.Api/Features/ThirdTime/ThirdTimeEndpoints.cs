using TournamentManager.Api.Features.Identity;
using TournamentManager.Api.Features.Tournaments;
using TournamentManager.Application.Features.ThirdTime;
using TournamentManager.Domain.ThirdTime;

namespace TournamentManager.Api.Features.ThirdTime;

public static class ThirdTimeEndpoints
{
    public static void MapThirdTimeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/tournaments/{id:guid}/third-time").RequireAuthorization("OrganizeTournaments")
            .AddEndpointFilter<TournamentErrorsFilter>().AddEndpointFilter<CsrfFilter>()
            .AddEndpointFilter(async (context, next) =>
            {
                context.HttpContext.Response.Headers.CacheControl = "no-store";
                try { return await next(context); }
                catch (ThirdTimeRuleException e) { return Results.BadRequest(new { message = e.Message }); }
                catch (ThirdTimeConflictException e) { return Results.Conflict(new { message = e.Message }); }
                catch (ThirdTimeReadOnlyException e) { return Results.Json(new { message = e.Message, code = "module_read_only" }, statusCode: 403); }
            });
        group.MapGet("", async (Guid id, ThirdTimeHandler handler, CancellationToken ct) =>
            await handler.GetAsync(id, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        group.MapPut("", async (Guid id, SaveThirdTime command, ThirdTimeHandler handler, CancellationToken ct) =>
            await handler.SaveEventAsync(id, command, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        group.MapPost("/purchases", async (Guid id, PurchaseRequest command, ThirdTimeHandler handler, CancellationToken ct) =>
            await handler.PurchaseAsync(id, command, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        group.MapPost("/transfers", async (Guid id, TransferRequest command, ThirdTimeHandler handler, CancellationToken ct) =>
            await handler.TransferAsync(id, command, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        group.MapPost("/exclusions", async (Guid id, ExclusionRequest command, ThirdTimeHandler handler, CancellationToken ct) =>
            await handler.ExcludeAsync(id, command, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        group.MapPost("/voids", async (Guid id, VoidRequest command, ThirdTimeHandler handler, CancellationToken ct) =>
            await handler.VoidAsync(id, command, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        group.MapPost("/guests", async (Guid id, SaveThirdTimeGuest command, ThirdTimeHandler handler, CancellationToken ct) =>
            await handler.SaveGuestAsync(id, null, command, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        group.MapPut("/guests/{guestId:guid}", async (Guid id, Guid guestId, SaveThirdTimeGuest command, ThirdTimeHandler handler, CancellationToken ct) =>
            await handler.SaveGuestAsync(id, guestId, command, ct) is { } result ? Results.Ok(result) : Results.NotFound());
    }
}
