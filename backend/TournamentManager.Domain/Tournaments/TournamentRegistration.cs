using TournamentManager.Domain.Decks;

namespace TournamentManager.Domain.Tournaments;

public sealed class TournamentRegistration
{
    private TournamentRegistration() { }
    private readonly List<TournamentDeckSnapshot> _snapshots = [];
    public Guid Id { get; private set; }
    public Guid TournamentId { get; private set; }
    public Guid PlayerId { get; private set; }
    public Guid? RegisteredByOrganizerId { get; private set; }
    public DateTimeOffset RegisteredAt { get; private set; }
    public int? PublicSnapshotNumber { get; private set; }
    public int VisibilityVersion { get; private set; }
    public DateTimeOffset? VisibilityChangedAt { get; private set; }

    public void SetDeckVisibility(bool visible, int snapshotNumber, int expectedVersion, DateTimeOffset now)
    {
        if (VisibilityVersion != expectedVersion || Snapshot is null || Snapshot.Number != snapshotNumber)
            throw new TournamentConflictException("La presentación o su visibilidad cambiaron. Recargá antes de continuar.");
        PublicSnapshotNumber = visible ? snapshotNumber : null;
        VisibilityVersion++;
        VisibilityChangedAt = now;
    }
    public IReadOnlyCollection<TournamentDeckSnapshot> Snapshots => _snapshots.AsReadOnly();
    public TournamentDeckSnapshot? Snapshot => _snapshots.OrderByDescending(s => s.Number).FirstOrDefault();

    public static TournamentRegistration Create(Tournament tournament, Guid playerId, DateTimeOffset now)
    {
        if (playerId == Guid.Empty) throw new TournamentRuleViolationException("La inscripción requiere un jugador.");
        tournament.RecordParticipationChange();
        return new() { Id = Guid.NewGuid(), TournamentId = tournament.Id, PlayerId = playerId, RegisteredAt = now };
    }

    public static TournamentRegistration RegisterGuest(Tournament tournament, Players.Player guest, DateTimeOffset now)
    {
        if (guest.AccountId.HasValue) throw new TournamentRuleViolationException("El jugador ya tiene cuenta.");
        var registration = Create(tournament, guest.Id, now);
        registration.RegisteredByOrganizerId = tournament.OrganizerPlayerId;
        return registration;
    }

    public void PresentGuestDeck(Tournament tournament, Deck deck, DateTimeOffset now)
    {
        if (RegisteredByOrganizerId != tournament.OrganizerPlayerId || tournament.Id != TournamentId ||
            deck.OwnerPlayerId != PlayerId || deck.GameId != tournament.GameId)
            throw new TournamentRuleViolationException("Solo se puede cargar el mazo de un invitado propio.");
        if (Snapshot is not null) throw new TournamentConflictException("El invitado ya presentó mazo.");
        tournament.RecordParticipationChange();
        _snapshots.Add(new TournamentDeckSnapshot(Id, deck, 1, tournament.OrganizerPlayerId, "Presentación manual", now));
    }

    public void CorrectGuestDeck(Tournament tournament, Deck deck, Games.Game game, string? name,
        string? listText, Guid[]? factionIds, string? reason, DateTimeOffset now)
    {
        var previous = Snapshot;
        if (RegisteredByOrganizerId != tournament.OrganizerPlayerId || tournament.Id != TournamentId ||
            previous is null || deck.OwnerPlayerId != PlayerId || deck.GameId != tournament.GameId ||
            previous.SourceDeckId != deck.Id || previous.SourceRevision != deck.CurrentRevisionNumber)
            throw new TournamentRuleViolationException("Solo se puede corregir la presentación vigente de un invitado propio.");
        var note = reason?.Trim() ?? "";
        if (note.Length is < 1 or > 500)
            throw new TournamentRuleViolationException("Indicá un motivo de entre 1 y 500 caracteres.");
        if (listText is null)
            throw new TournamentRuleViolationException("Enviá la lista de cartas, aunque esté vacía.");
        if (name?.Trim() == previous.Name && listText == previous.ListText &&
            factionIds is not null && previous.FactionIds.ToHashSet().SetEquals(factionIds))
            throw new TournamentRuleViolationException("No hay cambios en el mazo.");
        if (tournament.Status != TournamentStatus.Draft)
            throw new TournamentRuleViolationException("Solo podés editar antes del inicio.");
        deck.Edit(game, name, listText, factionIds, deck.Version);
        tournament.RecordParticipationChange();
        _snapshots.Add(new TournamentDeckSnapshot(Id, deck, previous.Number + 1, tournament.OrganizerPlayerId, note, now));
    }

    public void Present(Tournament tournament, Deck deck, int expectedDeckVersion, DateTimeOffset now)
    {
        if (tournament.Id != TournamentId || deck.GameId != tournament.GameId || deck.OwnerPlayerId != PlayerId)
            throw new TournamentRuleViolationException("Debés presentar un mazo propio del juego del torneo.");
        if (Snapshot is not null) throw new TournamentConflictException("Ya presentaste un mazo. Usá la acción de reemplazo antes del inicio.");
        if (deck.IsArchived || deck.Version != expectedDeckVersion)
            throw new TournamentConflictException("El mazo cambió o está archivado. Recargá tu biblioteca.");
        tournament.RecordParticipationChange();
        _snapshots.Add(new TournamentDeckSnapshot(Id, deck, 1, PlayerId, "Presentación inicial", now));
    }

    public void Replace(Tournament tournament, Deck deck, int expectedDeckVersion, int expectedPresentationVersion, string? reason, DateTimeOffset now)
    {
        if (tournament.Id != TournamentId || deck.GameId != tournament.GameId || deck.OwnerPlayerId != PlayerId)
            throw new TournamentRuleViolationException("Debés presentar un mazo propio del juego del torneo.");
        if (Snapshot is null || Snapshot.Number != expectedPresentationVersion)
            throw new TournamentConflictException("La presentación cambió o no existe. Recargá antes de reemplazar.");
        if (deck.IsArchived || deck.Version != expectedDeckVersion)
            throw new TournamentConflictException("El mazo cambió o está archivado. Recargá tu biblioteca.");
        var normalizedReason = (reason ?? "").Trim();
        if (normalizedReason.Length is < 1 or > 500)
            throw new TournamentRuleViolationException("Indicá un motivo de entre 1 y 500 caracteres.");
        tournament.RecordParticipationChange();
        _snapshots.Add(new TournamentDeckSnapshot(Id, deck, Snapshot.Number + 1, PlayerId, normalizedReason, now));
        PublicSnapshotNumber = null;
        VisibilityVersion++;
    }
}

public sealed class TournamentDeckSnapshot
{
    private Guid[] _factionIds = [];
    private TournamentDeckSnapshot() { }
    internal TournamentDeckSnapshot(Guid registrationId, Deck deck, int number, Guid actorPlayerId, string reason, DateTimeOffset now)
    {
        RegistrationId = registrationId; SourceDeckId = deck.Id; SourceRevision = deck.CurrentRevisionNumber;
        GameId = deck.GameId; Name = deck.CurrentRevision.Name; ListText = deck.CurrentRevision.ListText;
        FormatId = deck.CurrentRevision.FormatId; FormatName = deck.CurrentRevision.FormatName;
        ArchetypeId = deck.CurrentRevision.ArchetypeId; ArchetypeName = deck.CurrentRevision.ArchetypeName;
        _factionIds = deck.CurrentRevision.FactionIds.ToArray(); PresentedAt = now;
        Number = number; ActorPlayerId = actorPlayerId; Reason = reason;
    }
    public Guid RegistrationId { get; private set; }
    public Guid SourceDeckId { get; private set; }
    public Guid? FormatId { get; private set; }
    public string? FormatName { get; private set; }
    public Guid? ArchetypeId { get; private set; }
    public string? ArchetypeName { get; private set; }
    public int SourceRevision { get; private set; }
    public Guid GameId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string ListText { get; private set; } = string.Empty;
    public IReadOnlyList<Guid> FactionIds => Array.AsReadOnly(_factionIds);
    public DateTimeOffset PresentedAt { get; private set; }
    public int Number { get; private set; }
    public Guid ActorPlayerId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
}
