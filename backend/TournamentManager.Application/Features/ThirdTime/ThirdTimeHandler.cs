using TournamentManager.Application.Features.Identity;
using TournamentManager.Application.Features.Tournaments;
using TournamentManager.Domain.ThirdTime;

namespace TournamentManager.Application.Features.ThirdTime;

public interface IThirdTimeStore
{
    Task<ThirdTimeEvent?> FindAsync(Guid id, CancellationToken ct);
    Task SaveAsync(ThirdTimeEvent value, bool isNew, CancellationToken ct);
}
public interface IThirdTimeModuleAccess
{
    Task<bool> EnabledAsync(CancellationToken ct);
    Task<IAsyncDisposable> AcquireWriteAsync(CancellationToken ct);
}
public sealed record SaveThirdTime(string? Name, string? Place, DateTimeOffset? ScheduledAt, string? Reason, int ExpectedVersion);
public sealed record SaveThirdTimeGuest(string? Name, string? Response, bool Attended, string? Reason, int ExpectedVersion);
public sealed record ThirdTimeView(bool Enabled, int Version, ThirdTimeRevision? Event,
    IReadOnlyList<ThirdTimeRevision> Guests, IReadOnlyList<ThirdTimeRevision> History);

public sealed class ThirdTimeHandler(ICurrentAccount current, IPlayerProfiles profiles, ITournamentDrafts tournaments,
    IThirdTimeStore store, IThirdTimeModuleAccess modules)
{
    private async Task<Guid?> OwnerAsync(Guid id, CancellationToken ct)
    {
        if (!current.CanOrganizeTournaments) throw new TournamentAccessDeniedException();
        var player = await profiles.FindByAccountAsync(current.AccountId ?? throw new UnauthorizedAccessException(), ct);
        if (player is null) throw new UnauthorizedAccessException();
        return await tournaments.FindOwnedAsync(id, player.Id, ct) is null ? null : player.Id;
    }
    private async Task<ThirdTimeView> ViewAsync(Guid id, CancellationToken ct)
    {
        var value = await store.FindAsync(id, ct);
        var history = value?.Revisions.OrderByDescending(r => r.Number).ToArray() ?? [];
        return new(await modules.EnabledAsync(ct), value?.Version ?? 0, history.FirstOrDefault(r => r.GuestId is null),
            history.Where(r => r.GuestId is not null).DistinctBy(r => r.GuestId).OrderBy(r => r.Name).ThenBy(r => r.GuestId).ToArray(), history);
    }
    public async Task<ThirdTimeView?> GetAsync(Guid id, CancellationToken ct) =>
        await OwnerAsync(id, ct) is null ? null : await ViewAsync(id, ct);
    public async Task<ThirdTimeView?> SaveEventAsync(Guid id, SaveThirdTime command, CancellationToken ct)
    {
        if (await OwnerAsync(id, ct) is not { } actor) return null;
        await using var access = await modules.AcquireWriteAsync(ct);
        var existing = await store.FindAsync(id, ct);
        var value = existing ?? ThirdTimeEvent.Create(id);
        value.Record(null, command.Name, command.Place, command.ScheduledAt, null, false, command.Reason,
            command.ExpectedVersion, actor, DateTimeOffset.UtcNow);
        await store.SaveAsync(value, existing is null, ct);
        return await ViewAsync(id, ct);
    }
    public async Task<ThirdTimeView?> SaveGuestAsync(Guid id, Guid? guestId, SaveThirdTimeGuest command, CancellationToken ct)
    {
        if (await OwnerAsync(id, ct) is not { } actor) return null;
        await using var access = await modules.AcquireWriteAsync(ct);
        var value = await store.FindAsync(id, ct) ?? throw new ThirdTimeRuleException("Creá el evento primero.");
        if (guestId is not null && !value.Revisions.Any(r => r.GuestId == guestId)) return null;
        value.Record(guestId ?? Guid.NewGuid(), command.Name, null, null, command.Response, command.Attended,
            command.Reason, command.ExpectedVersion, actor, DateTimeOffset.UtcNow);
        await store.SaveAsync(value, false, ct);
        return await ViewAsync(id, ct);
    }
}
