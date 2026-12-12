using TournamentManager.Api.Features.Identity;
using TournamentManager.Api.Features.Tournaments;
using TournamentManager.Application.Features.Finance;
using TournamentManager.Domain.Finance;
using TournamentManager.Api.Features.System;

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
                catch (ReceiptTooLargeException e) { return Results.Json(new { message = e.Message }, statusCode: 413); }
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
        group.MapPost("/entries/{entryId:guid}/receipts", async (Guid id, Guid entryId, HttpRequest request, FinanceHandler handler, CancellationToken ct) =>
        {
            if (!int.TryParse(request.Headers["X-Finance-Version"], out var version))
                return Results.BadRequest(new { message = "Falta la versión de finanzas." });
            string name, reason;
            try
            {
                name = Uri.UnescapeDataString(request.Headers["X-Receipt-Name"].ToString());
                reason = Uri.UnescapeDataString(request.Headers["X-Receipt-Reason"].ToString());
            }
            catch (UriFormatException) { return Results.BadRequest(new { message = "Nombre o motivo inválido." }); }
            return await handler.AttachReceiptAsync(id, entryId, name, request.ContentType, reason, version, request.Body, ct)
                is { } result ? Results.Ok(result) : Results.NotFound();
        }).WithMetadata(new ReceiptUploadMetadata()).RequireRateLimiting("expensive");
        group.MapGet("/entries/{entryId:guid}/receipts/{receiptId:guid}", async (Guid id, Guid entryId, Guid receiptId,
            HttpResponse response, FinanceHandler handler, CancellationToken ct) =>
        {
            var download = await handler.DownloadReceiptAsync(id, entryId, receiptId, ct);
            if (download is null) return Results.NotFound();
            response.Headers.XContentTypeOptions = "nosniff";
            response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'";
            return Results.File(download.Content, download.Receipt.MediaType, download.Receipt.FileName);
        }).RequireRateLimiting("expensive");
        return app;
    }
}

public sealed class ReceiptUploadMetadata;
