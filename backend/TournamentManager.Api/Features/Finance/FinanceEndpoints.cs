using TournamentManager.Api.Features.Identity;
using TournamentManager.Api.Features.Tournaments;
using TournamentManager.Application.Features.Finance;
using TournamentManager.Domain.Finance;

namespace TournamentManager.Api.Features.Finance;

public static class FinanceEndpoints
{
    public static IEndpointRouteBuilder MapFinanceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/tournaments/{id:guid}/finance").RequireAuthorization("OrganizeTournaments")
            .AddEndpointFilter<TournamentErrorsFilter>().AddEndpointFilter<CsrfFilter>()
            .AddEndpointFilter(async (context, next) =>
            {
                context.HttpContext.Response.Headers.CacheControl = "no-store";
                try { return await next(context); }
                catch (FinanceRuleException e) { return Results.BadRequest(new { message = e.Message }); }
                catch (FinanceConflictException e) { return Results.Conflict(new { message = e.Message }); }
                catch (FinanceReadOnlyException e) { return Results.Json(new { message = e.Message, code = "module_read_only" }, statusCode: 403); }
            });
        group.MapGet("", async (Guid id, FinanceHandler handler, CancellationToken ct) =>
            await handler.GetAsync(id, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        group.MapPut("", async (Guid id, ConfigureFinance command, FinanceHandler handler, CancellationToken ct) =>
            await handler.ConfigureAsync(id, command, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        group.MapPut("/budget", async (Guid id, SaveTournamentBudget command, FinanceHandler handler, CancellationToken ct) =>
            await handler.SaveBudgetAsync(id, command, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        group.MapPost("/budget/apply-price", async (Guid id, ApplyBudgetPrice command, FinanceHandler handler, CancellationToken ct) =>
            await handler.ApplyBudgetPriceAsync(id, command, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        group.MapPost("/entries", async (Guid id, RecordFinanceEntry command, FinanceHandler handler, CancellationToken ct) =>
            await handler.RecordAsync(id, command, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        group.MapPost("/entries/{entryId:guid}/void", async (Guid id, Guid entryId, VoidFinanceEntry command, FinanceHandler handler, CancellationToken ct) =>
            await handler.VoidAsync(id, entryId, command, ct) is { } result ? Results.Ok(result) : Results.NotFound());
        return app;
    }
}
