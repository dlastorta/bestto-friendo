namespace TournamentManager.Domain.Finance;

public sealed record BudgetLine(string Category, decimal Amount);

public sealed class BudgetRevision
{
    private readonly List<BudgetLine> lines = [];
    private BudgetRevision() { }
    internal BudgetRevision(Guid tournamentId, int revision, string currency, IEnumerable<BudgetLine> items,
        int estimatedPaidEntries, decimal reservePercent, string reason, Guid actor, DateTimeOffset at,
        decimal? previousEntryFee = null, decimal? appliedEntryFee = null)
    {
        TournamentId = tournamentId; Revision = revision; Currency = currency;
        lines.AddRange(items.Select(l => new BudgetLine(l.Category, l.Amount)));
        EstimatedPaidEntries = estimatedPaidEntries; ReservePercent = reservePercent;
        Reason = reason; ActorPlayerId = actor; At = at;
        PreviousEntryFee = previousEntryFee; AppliedEntryFee = appliedEntryFee;
    }
    public Guid TournamentId { get; private set; }
    public int Revision { get; private set; }
    public string Currency { get; private set; } = "";
    public int FormulaVersion { get; private set; } = 1;
    public IReadOnlyCollection<BudgetLine> Lines => lines.AsReadOnly();
    public int EstimatedPaidEntries { get; private set; }
    public decimal ReservePercent { get; private set; }
    public string Reason { get; private set; } = "";
    public Guid ActorPlayerId { get; private set; }
    public DateTimeOffset At { get; private set; }
    public decimal? PreviousEntryFee { get; private set; }
    public decimal? AppliedEntryFee { get; private set; }
    public decimal Total => lines.Sum(l => l.Amount);
    public decimal? SuggestedEntryFee => EstimatedPaidEntries == 0 ? null :
        decimal.Ceiling(Total * (1 + ReservePercent / 100m) * 100m / EstimatedPaidEntries) / 100m;
}
