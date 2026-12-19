using TournamentManager.Application.Features.Decks;
using TournamentManager.Application.Features.Games;
using TournamentManager.Application.Features.Identity;
using TournamentManager.Domain.Decks;
using TournamentManager.Domain.Games;
using TournamentManager.Domain.Players;
using TournamentManager.Domain.Tournaments;

namespace TournamentManager.Application.Features.Tournaments;

public record RegisterGuest(string? DisplayName, int? ExpectedParticipationVersion);
public record GuestDeck(string? Name, string? ListText, Guid[]? FactionIds, int? ExpectedParticipationVersion);
public record CorrectGuestDeck(string? Name, string? ListText, Guid[]? FactionIds, string? Reason,
    int? ExpectedParticipationVersion, int? ExpectedPresentationVersion);
public record GuestDeckDetail(string Name, string ListText, Guid[] FactionIds, int PresentationVersion);

public interface IGuestRegistrationStore
{
    Task AddGuestAsync(Player guest, TournamentRegistration registration, CancellationToken ct);
    Task AddDeckAsync(Deck deck, CancellationToken ct);
}

public sealed class GuestRegistrationHandler(ICurrentAccount current, IPlayerProfiles profiles,
    ITournamentDrafts drafts, ITournamentRegistrations registrations, IGameCatalog games, IGuestRegistrationStore store,
    IDeckLibrary decks)
{
    private async Task<Tournament?> OwnedAsync(Guid id, CancellationToken ct)
    {
        if (!current.CanOrganizeTournaments) throw new TournamentAccessDeniedException();
        var actor = await profiles.FindByAccountAsync(current.AccountId ?? throw new UnauthorizedAccessException(), ct)
            ?? throw new UnauthorizedAccessException();
        return await drafts.FindOwnedAsync(id, actor.Id, ct);
    }

    private async Task<Tournament?> OwnedAsync(Guid id, int? version, CancellationToken ct)
    {
        var tournament = await OwnedAsync(id, ct);
        if (tournament is not null && tournament.ParticipationVersion != version)
            throw new TournamentConflictException("Las inscripciones cambiaron. Recargá el detalle del torneo.");
        return tournament;
    }

    public async Task<bool> RegisterAsync(Guid id, RegisterGuest command, CancellationToken ct)
    {
        var tournament = await OwnedAsync(id, command.ExpectedParticipationVersion, ct);
        if (tournament is null) return false;
        Player guest;
        try { guest = Player.Guest(command.DisplayName); }
        catch (PlayerRuleViolationException e) { throw new TournamentRuleViolationException(e.Message); }
        var registration = TournamentRegistration.RegisterGuest(tournament, guest, DateTimeOffset.UtcNow);
        await store.AddGuestAsync(guest, registration, ct);
        return true;
    }

    public async Task<GuestDeckDetail?> GetDeckAsync(Guid id, Guid playerId, CancellationToken ct)
    {
        var tournament = await OwnedAsync(id, ct);
        if (tournament?.Status != TournamentStatus.Draft) return null;
        var registration = await registrations.FindAsync(id, playerId, ct);
        if (registration?.RegisteredByOrganizerId != tournament.OrganizerPlayerId ||
            registration.Snapshot is not { } snapshot) return null;
        return new(snapshot.Name, snapshot.ListText, snapshot.FactionIds.ToArray(), snapshot.Number);
    }

    public async Task<bool> CorrectAsync(Guid id, Guid playerId, CorrectGuestDeck command, CancellationToken ct)
    {
        var tournament = await OwnedAsync(id, command.ExpectedParticipationVersion, ct);
        if (tournament is null) return false;
        var registration = await registrations.FindAsync(id, playerId, ct);
        if (registration?.RegisteredByOrganizerId != tournament.OrganizerPlayerId ||
            registration.Snapshot is not { } snapshot) return false;
        if (snapshot.Number != command.ExpectedPresentationVersion)
            throw new TournamentConflictException("La presentación cambió. Volvé a abrir el mazo.");
        var deck = await decks.FindOwnedAsync(snapshot.SourceDeckId, playerId, ct);
        var game = await games.FindAsync(tournament.GameId, ct);
        if (deck is null || game is null) return false;
        try
        {
            registration.CorrectGuestDeck(tournament, deck, game, command.Name, command.ListText,
                command.FactionIds, command.Reason, DateTimeOffset.UtcNow);
        }
        catch (Exception e) when (e is GameRuleViolationException or DeckRuleViolationException)
        { throw new TournamentRuleViolationException(e.Message); }
        await registrations.SaveAsync(ct);
        return true;
    }

    public async Task<bool> PresentAsync(Guid id, Guid playerId, GuestDeck command, CancellationToken ct)
    {
        var tournament = await OwnedAsync(id, command.ExpectedParticipationVersion, ct);
        if (tournament is null) return false;
        var registration = await registrations.FindAsync(id, playerId, ct);
        if (registration?.RegisteredByOrganizerId != tournament.OrganizerPlayerId) return false;
        var game = await games.FindAsync(tournament.GameId, ct);
        if (game is null) return false;
        Deck deck;
        try { deck = Deck.Create(playerId, game, command.Name, command.ListText, command.FactionIds); }
        catch (Exception e) when (e is GameRuleViolationException or DeckRuleViolationException)
        { throw new TournamentRuleViolationException(e.Message); }
        registration.PresentGuestDeck(tournament, deck, DateTimeOffset.UtcNow);
        await store.AddDeckAsync(deck, ct);
        return true;
    }
}
