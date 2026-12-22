namespace TournamentManager.Domain.Tournaments;

public sealed class PlayoffBracket
{
    private Guid[] _seedOrder = [];
    private int[] _sourcePositions = [];
    private readonly List<PlayoffMatch> _matches = [];
    private PlayoffBracket() { }
    public Guid Id { get; private set; }
    public Guid TournamentId { get; private set; }
    public int Revision { get; private set; }
    public int AlgorithmVersion { get; private set; } = 1;
    public int SourceMatchesVersion { get; private set; }
    public int SourceResultsVersion { get; private set; }
    public Guid ActorPlayerId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public string Reason { get; private set; } = "";
    public DateTimeOffset? StartedAt { get; private set; }
    public Guid? StartedByPlayerId { get; private set; }
    public IReadOnlyList<Guid> SeedOrder => Array.AsReadOnly(_seedOrder);
    public IReadOnlyList<int> SourcePositions => Array.AsReadOnly(_sourcePositions);
    public IReadOnlyCollection<PlayoffMatch> Matches => _matches.AsReadOnly();
    public Guid? ChampionId => _matches.SingleOrDefault(m => m.Stage == 3)?.WinnerId;

    internal static PlayoffBracket Create(Tournament tournament, IReadOnlyCollection<Guid> participants,
        IReadOnlyCollection<TournamentMatch> matches, IReadOnlyCollection<TournamentBye> byes,
        IReadOnlyList<Guid> draw, string? reason, Guid actor, DateTimeOffset now)
    {
        if (tournament.Status != TournamentStatus.InProgress || tournament.FinishedAt is not null || tournament.StartedRules is null)
            throw new TournamentConflictException("El Top requiere un torneo en curso que todavía no haya finalizado.");
        if (tournament.CurrentPlayoff?.StartedAt is not null)
            throw new TournamentConflictException("El Top ya comenzó; no se puede regenerar.");
        if (participants.Distinct().Count() != participants.Count)
            throw new TournamentRuleViolationException("El Top 8 requiere al menos ocho inscriptos distintos.");
        if (matches.Any(m => m.TournamentId != tournament.Id) || byes.Any(b => b.TournamentId != tournament.Id))
            throw new TournamentRuleViolationException("Las asignaciones deben pertenecer al torneo.");
        var active = matches.Where(m => !m.IsSuperseded).ToArray();
        if (active.Length == 0) throw new TournamentConflictException("Completá al menos una ronda suiza.");
        RoundProgress.EnsureComplete(participants, active, byes.Where(b => !b.IsSuperseded).ToArray(), tournament);
        if (draw.Count != participants.Count || !draw.ToHashSet().SetEquals(participants))
            throw new TournamentRuleViolationException("El sorteo debe contener a todos los inscriptos una sola vez.");
        var note = (reason ?? "").Trim();
        if (note.Length > 500 || (tournament.CurrentPlayoff is not null && note.Length == 0))
            throw new TournamentRuleViolationException("Regenerar requiere un motivo de entre 1 y 500 caracteres.");
        var lottery = draw.Select((id, index) => (id, index)).ToDictionary(x => x.id, x => x.index);
        var ordered = TournamentStandings.Calculate(participants, active, tournament.StartedRules, byes)
            .Where(s => tournament.WithdrawalRound(s.PlayerId) is null)
            .OrderBy(s => s.Position).ThenBy(s => lottery[s.PlayerId]).ToArray();
        var bracket = new PlayoffBracket { Id = Guid.NewGuid(), TournamentId = tournament.Id,
            Revision = tournament.Playoffs.Count + 1, ActorPlayerId = actor, CreatedAt = now,
            Reason = note.Length == 0 ? "Generación inicial" : note,
            SourceMatchesVersion = tournament.MatchesVersion, SourceResultsVersion = tournament.ResultsVersion,
            _seedOrder = ordered.Select(s => s.PlayerId).ToArray(), _sourcePositions = ordered.Select(s => s.Position).ToArray() };
        foreach (var (one, two) in new[] { (0, 7), (3, 4), (1, 6), (2, 5) })
            bracket._matches.Add(PlayoffMatch.Create(bracket.Id, 1, bracket._matches.Count + 1,
                bracket._seedOrder[one], bracket._seedOrder[two], actor, now));
        return bracket;
    }

    internal void Start(Tournament tournament, Guid actor, DateTimeOffset now)
    {
        if (StartedAt is not null) throw new TournamentConflictException("El Top ya comenzó.");
        if (SourceResultsVersion != tournament.ResultsVersion)
            throw new TournamentConflictException("Los resultados suizos cambiaron. Regenerá el cuadro antes de iniciar.");
        StartedAt = now; StartedByPlayerId = actor;
    }

    internal void Advance(Guid actor, DateTimeOffset now)
    {
        if (StartedAt is null) throw new TournamentConflictException("Iniciá el Top antes de avanzar.");
        var stage = _matches.Max(m => m.Stage);
        if (stage == 3) throw new TournamentConflictException("La final ya fue generada.");
        var previous = _matches.Where(m => m.Stage == stage).OrderBy(m => m.Slot).ToArray();
        if (previous.Any(m => m.WinnerId is null)) throw new TournamentConflictException("Completá todos los resultados de la fase.");
        for (var i = 0; i < previous.Length; i += 2)
            _matches.Add(PlayoffMatch.Create(Id, stage + 1, i / 2 + 1, previous[i].WinnerId!.Value,
                previous[i + 1].WinnerId!.Value, actor, now));
    }

    internal void Record(Guid matchId, string? outcome, string? kind, string? reason, int expectedVersion, Guid actor, DateTimeOffset now)
    {
        if (StartedAt is null) throw new TournamentConflictException("Iniciá el Top antes de cargar resultados.");
        var match = _matches.SingleOrDefault(m => m.Id == matchId)
            ?? throw new TournamentRuleViolationException("La partida no pertenece al cuadro vigente.");
        if (_matches.Any(m => m.Stage > match.Stage) && outcome != match.CurrentResult?.Outcome)
            throw new TournamentConflictException("No se puede cambiar el ganador después de generar la fase siguiente.");
        match.Record(outcome, kind, reason, expectedVersion, actor, now);
    }
}

public sealed class PlayoffMatch
{
    private readonly List<PlayoffResult> _results = [];
    private PlayoffMatch() { }
    public Guid Id { get; private set; }
    public Guid BracketId { get; private set; }
    public int Stage { get; private set; }
    public int Slot { get; private set; }
    public Guid PlayerOneId { get; private set; }
    public Guid PlayerTwoId { get; private set; }
    public Guid ActorPlayerId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyCollection<PlayoffResult> Results => _results.AsReadOnly();
    public PlayoffResult? CurrentResult => _results.MaxBy(r => r.Number);
    public Guid? WinnerId => CurrentResult is { } r ? r.Outcome == "PlayerOneWin" ? PlayerOneId : PlayerTwoId : null;
    internal static PlayoffMatch Create(Guid bracket, int stage, int slot, Guid one, Guid two, Guid actor, DateTimeOffset now) =>
        new() { Id = Guid.NewGuid(), BracketId = bracket, Stage = stage, Slot = slot, PlayerOneId = one, PlayerTwoId = two,
            ActorPlayerId = actor, CreatedAt = now };
    internal void Record(string? outcome, string? kind, string? reason, int expectedVersion, Guid actor, DateTimeOffset now)
    {
        if (Version != expectedVersion) throw new TournamentConflictException("El resultado cambió. Recargá antes de guardar.");
        if (outcome is not ("PlayerOneWin" or "PlayerTwoWin") || kind is not ("Played" or "Forfeit"))
            throw new TournamentRuleViolationException("Una eliminatoria requiere ganador y tipo jugada o forfeit.");
        var note = (reason ?? "").Trim();
        if (note.Length > 500 || (Version > 0 && note.Length == 0))
            throw new TournamentRuleViolationException("Corregir requiere un motivo de entre 1 y 500 caracteres.");
        _results.Add(new(Id, ++Version, outcome, kind, note.Length == 0 ? "Carga inicial" : note, actor, now));
    }
}

public sealed class PlayoffResult
{
    private PlayoffResult() { }
    internal PlayoffResult(Guid match, int number, string outcome, string kind, string reason, Guid actor, DateTimeOffset now)
    { MatchId = match; Number = number; Outcome = outcome; Kind = kind; Reason = reason; ActorPlayerId = actor; RecordedAt = now; }
    public Guid MatchId { get; private set; }
    public int Number { get; private set; }
    public string Outcome { get; private set; } = "";
    public string Kind { get; private set; } = "";
    public string Reason { get; private set; } = "";
    public Guid ActorPlayerId { get; private set; }
    public DateTimeOffset RecordedAt { get; private set; }
}
