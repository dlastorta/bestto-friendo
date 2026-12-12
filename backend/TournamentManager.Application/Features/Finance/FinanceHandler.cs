using TournamentManager.Application.Features.Clients;
using TournamentManager.Application.Features.Identity;
using TournamentManager.Application.Features.Tournaments;
using TournamentManager.Domain.Finance;

namespace TournamentManager.Application.Features.Finance;

public sealed class FinanceReadOnlyException() : Exception("El módulo está deshabilitado: solo se permite consultar.");

public interface IClientModuleAccess
{
    Task<bool> FinanceEnabledAsync(CancellationToken ct);
    Task<IAsyncDisposable> AcquireFinanceWriteAsync(CancellationToken ct);
}
public interface ITournamentFinance
{
    Task<TournamentLedger?> FindAsync(Guid tournamentId, CancellationToken ct);
    Task SaveAsync(TournamentLedger ledger, bool isNew, CancellationToken ct);
}
public sealed record ConfigureFinance(string? Currency, decimal EntryFee, int ExpectedVersion);
public sealed record RecordFinanceEntry(string? Kind, Guid? PlayerId, decimal Amount, string? Category, string? Description, int ExpectedVersion);
public sealed record VoidFinanceEntry(string? Reason, int ExpectedVersion);
public sealed record SaveTournamentBudget(IReadOnlyList<BudgetLine>? Lines, int EstimatedPaidEntries,
    decimal ReservePercent, string? Reason, int ExpectedVersion);
public sealed record ApplyBudgetPrice(int ExpectedBudgetRevision, int ExpectedVersion);
public sealed record BudgetView(int Revision, string Currency, IReadOnlyCollection<BudgetLine> Lines,
    int EstimatedPaidEntries, decimal ReservePercent, decimal Total, decimal? SuggestedEntryFee,
    string Reason, Guid ActorPlayerId, DateTimeOffset At, decimal? PreviousEntryFee, decimal? AppliedEntryFee);
public sealed record FinanceParticipant(string DisplayName, PlayerBalance Balance);
public sealed record FinanceEntry(Guid Id, string Kind, Guid? PlayerId, decimal Amount, string Category,
    string Description, Guid ActorPlayerId, DateTimeOffset At, Guid? VoidedBy, DateTimeOffset? VoidedAt, string? VoidReason);
public sealed record FinanceView(bool Enabled, string? Currency, decimal EntryFee, int Version, decimal Income,
    decimal Expenses, decimal CashBalance, IReadOnlyList<FinanceParticipant> Participants, IReadOnlyCollection<FinanceEntry> Entries,
    BudgetView? Budget = null, IReadOnlyList<BudgetView>? BudgetHistory = null);

public sealed class FinanceHandler(ICurrentAccount current, IPlayerProfiles profiles, ITournamentDrafts tournaments,
    ITournamentRegistrations registrations, ITournamentFinance store, IClientModuleAccess modules)
{
    private static BudgetView Budget(BudgetRevision b) => new(b.Revision, b.Currency, b.Lines, b.EstimatedPaidEntries,
        b.ReservePercent, b.Total, b.SuggestedEntryFee, b.Reason, b.ActorPlayerId, b.At, b.PreviousEntryFee, b.AppliedEntryFee);
    private async Task<Guid?> OwnerAsync(Guid id, CancellationToken ct)
    {
        if (!current.CanOrganizeTournaments) throw new TournamentAccessDeniedException();
        var player = await profiles.FindByAccountAsync(current.AccountId ?? throw new UnauthorizedAccessException(), ct);
        if (player is null) throw new UnauthorizedAccessException();
        return await tournaments.FindOwnedAsync(id, player.Id, ct) is null ? null : player.Id;
    }
    private async Task<FinanceView> ViewAsync(Guid id, CancellationToken ct)
    {
        var ledger = await store.FindAsync(id, ct);
        var participants = await registrations.ListParticipantsAsync(id, ct);
        return new(await modules.FinanceEnabledAsync(ct), ledger?.Currency, ledger?.EntryFee ?? 0, ledger?.Version ?? 0,
            ledger?.Income ?? 0, ledger?.Expenses ?? 0, ledger?.CashBalance ?? 0,
            participants.Select(p => new FinanceParticipant(p.DisplayName, ledger?.Balance(p.PlayerId) ?? new(p.PlayerId, 0, 0, 0, 0, 0))).ToArray(),
            ledger?.Entries.OrderBy(e => e.At).ThenBy(e => e.Id).Select(e => new FinanceEntry(e.Id, e.Kind, e.PlayerId,
                e.Amount, e.Category, e.Description, e.ActorPlayerId, e.At, e.VoidedBy, e.VoidedAt, e.VoidReason)).ToArray() ?? [],
            ledger?.CurrentBudget is { } budget ? Budget(budget) : null,
            ledger?.Budgets.OrderByDescending(b => b.Revision).Select(Budget).ToArray() ?? []);
    }
    public async Task<FinanceView?> GetAsync(Guid id, CancellationToken ct) =>
        await OwnerAsync(id, ct) is null ? null : await ViewAsync(id, ct);

    public async Task<FinanceView?> SaveBudgetAsync(Guid id, SaveTournamentBudget command, CancellationToken ct)
    {
        if (await OwnerAsync(id, ct) is not { } actor) return null;
        await using var access = await modules.AcquireFinanceWriteAsync(ct);
        var ledger = await store.FindAsync(id, ct) ?? throw new FinanceRuleException("Configurá moneda y precio primero.");
        ledger.SaveBudget(command.Lines, command.EstimatedPaidEntries, command.ReservePercent, command.Reason,
            command.ExpectedVersion, actor, DateTimeOffset.UtcNow);
        await store.SaveAsync(ledger, false, ct);
        return await ViewAsync(id, ct);
    }

    public async Task<FinanceView?> ApplyBudgetPriceAsync(Guid id, ApplyBudgetPrice command, CancellationToken ct)
    {
        if (await OwnerAsync(id, ct) is not { } actor) return null;
        await using var access = await modules.AcquireFinanceWriteAsync(ct);
        var ledger = await store.FindAsync(id, ct) ?? throw new FinanceRuleException("Configurá moneda y precio primero.");
        ledger.ApplyBudgetPrice(command.ExpectedBudgetRevision, command.ExpectedVersion, actor, DateTimeOffset.UtcNow);
        await store.SaveAsync(ledger, false, ct);
        return await ViewAsync(id, ct);
    }
    public async Task<FinanceView?> ConfigureAsync(Guid id, ConfigureFinance command, CancellationToken ct)
    {
        if (await OwnerAsync(id, ct) is null) return null;
        await using var access = await modules.AcquireFinanceWriteAsync(ct);
        var ledger = await store.FindAsync(id, ct);
        var isNew = ledger is null;
        if (isNew && command.ExpectedVersion != 0) throw new FinanceConflictException("Recargá la configuración.");
        if (ledger is null) ledger = TournamentLedger.Create(id, command.Currency, command.EntryFee);
        else ledger.Configure(command.Currency, command.EntryFee, command.ExpectedVersion);
        await store.SaveAsync(ledger, isNew, ct);
        return await ViewAsync(id, ct);
    }
    public async Task<FinanceView?> RecordAsync(Guid id, RecordFinanceEntry command, CancellationToken ct)
    {
        if (await OwnerAsync(id, ct) is not { } actor) return null;
        await using var access = await modules.AcquireFinanceWriteAsync(ct);
        var ledger = await store.FindAsync(id, ct) ?? throw new FinanceRuleException("Configurá moneda y precio primero.");
        if (command.PlayerId is { } player && !(await registrations.ListParticipantsAsync(id, ct)).Any(p => p.PlayerId == player))
            throw new FinanceRuleException("El jugador debe estar inscripto en este torneo.");
        ledger.Add(command.Kind, command.PlayerId, command.Amount, command.Category, command.Description, command.ExpectedVersion, actor, DateTimeOffset.UtcNow);
        await store.SaveAsync(ledger, false, ct);
        return await ViewAsync(id, ct);
    }
    public async Task<FinanceView?> VoidAsync(Guid id, Guid entryId, VoidFinanceEntry command, CancellationToken ct)
    {
        if (await OwnerAsync(id, ct) is not { } actor) return null;
        await using var access = await modules.AcquireFinanceWriteAsync(ct);
        var ledger = await store.FindAsync(id, ct) ?? throw new FinanceRuleException("No hay movimientos.");
        ledger.Void(entryId, command.Reason, command.ExpectedVersion, actor, DateTimeOffset.UtcNow);
        await store.SaveAsync(ledger, false, ct);
        return await ViewAsync(id, ct);
    }
}
