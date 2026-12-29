namespace TournamentManager.Domain.ThirdTime;

public sealed partial class ThirdTimeEvent
{
    private readonly List<ThirdTimeRevision> revisions = [];
    private ThirdTimeEvent() { }
    public Guid TournamentId { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyCollection<ThirdTimeRevision> Revisions => revisions.AsReadOnly();
    public static ThirdTimeEvent Create(Guid tournamentId) => new() { TournamentId = tournamentId };
    public void Record(Guid? guestId, string? name, string? place, DateTimeOffset? scheduledAt,
        string? response, bool attended, string? reason, int expectedVersion, Guid actor, DateTimeOffset now)
    {
        if (Version != expectedVersion) throw new ThirdTimeConflictException();
        if (actor == Guid.Empty || TournamentId == Guid.Empty) throw new ThirdTimeRuleException("Falta identificar el evento o el actor.");
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 120)
            throw new ThirdTimeRuleException("El nombre es obligatorio y admite hasta 120 caracteres.");
        if ((place?.Length ?? 0) > 300) throw new ThirdTimeRuleException("El lugar admite hasta 300 caracteres.");
        if (guestId == Guid.Empty) throw new ThirdTimeRuleException("Invitado inválido.");
        if (guestId is not null && !revisions.Any(r => r.GuestId is null))
            throw new ThirdTimeRuleException("Creá el evento antes de agregar invitados.");
        if (guestId is not null && response is not ("Yes" or "No" or "Unknown" or "NoAnswer"))
            throw new ThirdTimeRuleException("Respuesta inválida.");
        var previous = revisions.Any(r => r.GuestId == guestId);
        if ((previous && string.IsNullOrWhiteSpace(reason)) || (reason?.Length ?? 0) > 500)
            throw new ThirdTimeRuleException("Las correcciones requieren un motivo de hasta 500 caracteres.");
        revisions.Add(new ThirdTimeRevision(Guid.NewGuid(), TournamentId, ++Version, guestId, name.Trim(),
            guestId is null ? place?.Trim() ?? "" : "", guestId is null ? scheduledAt?.ToUniversalTime() : null,
            guestId is null ? null : response, guestId is not null && attended, reason?.Trim() ?? "", actor, now));
    }
}

public sealed record ThirdTimeRevision(Guid Id, Guid TournamentId, int Number, Guid? GuestId,
    string Name, string Place, DateTimeOffset? ScheduledAt, string? Response, bool Attended,
    string Reason, Guid ActorPlayerId, DateTimeOffset At);
public sealed class ThirdTimeRuleException(string message) : Exception(message);
public sealed class ThirdTimeConflictException() : Exception("El evento cambió. Recargá antes de guardar.");
public sealed class ThirdTimeReadOnlyException() : Exception("Tercer tiempo está deshabilitado: solo se permite consultar.");
