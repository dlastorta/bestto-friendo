namespace TournamentManager.Domain.Tournaments;

public sealed class TournamentWithdrawal
{
    private TournamentWithdrawal() { }
    internal TournamentWithdrawal(Guid tournamentId, int number, Guid playerId, int round, bool undo,
        string reason, Guid actor, DateTimeOffset now)
    {
        TournamentId = tournamentId;
        Number = number;
        PlayerId = playerId;
        Round = round;
        Undo = undo;
        Reason = reason;
        ActorPlayerId = actor;
        RecordedAt = now;
    }

    public Guid TournamentId { get; private set; }
    public int Number { get; private set; }
    public Guid PlayerId { get; private set; }
    public int Round { get; private set; }
    public bool Undo { get; private set; }
    public string Reason { get; private set; } = "";
    public Guid ActorPlayerId { get; private set; }
    public DateTimeOffset RecordedAt { get; private set; }
}
