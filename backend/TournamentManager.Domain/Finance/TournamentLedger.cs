namespace TournamentManager.Domain.Finance;

public sealed class TournamentLedger
{
    private readonly List<LedgerEntry> entries = [];
    private TournamentLedger() { }
    public Guid TournamentId { get; private set; }
    public string Currency { get; private set; } = "";
    public decimal EntryFee { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyCollection<LedgerEntry> Entries => entries.AsReadOnly();
    public static TournamentLedger Create(Guid tournamentId, string? currency, decimal fee)
    {
        if (tournamentId == Guid.Empty) throw new FinanceRuleException("Falta el torneo.");
        var ledger = new TournamentLedger { TournamentId = tournamentId };
        ledger.Configure(currency, fee, 0);
        return ledger;
    }
    public void Configure(string? currency, decimal fee, int expectedVersion)
    {
        CheckVersion(expectedVersion);
        if (entries.Count != 0) throw new FinanceRuleException("La moneda y el precio quedan fijos desde el primer movimiento.");
        var code = currency?.Trim().ToUpperInvariant() ?? "";
        if (code.Length != 3 || code.Any(c => c is < 'A' or > 'Z')) throw new FinanceRuleException("Indicá un código de moneda de tres letras.");
        ValidateMoney(fee, true);
        Currency = code; EntryFee = fee; Version++;
    }
    public LedgerEntry Add(string? kind, Guid? playerId, decimal amount, string? category, string? description,
        int expectedVersion, Guid actor, DateTimeOffset now)
    {
        CheckVersion(expectedVersion);
        if (kind is not ("Payment" or "Exemption" or "Expense")) throw new FinanceRuleException("Tipo de movimiento inválido.");
        if (kind == "Expense" ? playerId.HasValue : playerId is null || playerId == Guid.Empty)
            throw new FinanceRuleException("Pagos y exenciones requieren un inscripto; gastos no llevan jugador.");
        ValidateMoney(amount, false);
        if (actor == Guid.Empty) throw new FinanceRuleException("Falta el actor.");
        var text = description?.Trim() ?? "";
        var group = category?.Trim() ?? "";
        if (text.Length is < 1 or > 300 || group.Length > 80 || (kind == "Expense" && group.Length == 0))
            throw new FinanceRuleException("Indicá concepto (1–300 caracteres) y categoría para gastos (1–80).");
        if (kind == "Exemption" && Active.Where(e => e.Kind == "Exemption" && e.PlayerId == playerId).Sum(e => e.Amount) + amount > EntryFee)
            throw new FinanceRuleException("Las exenciones no pueden superar el precio de inscripción.");
        var entry = new LedgerEntry(Guid.NewGuid(), TournamentId, kind, playerId, amount, group, text, actor, now);
        entries.Add(entry); Version++;
        return entry;
    }
    public void Void(Guid entryId, string? reason, int expectedVersion, Guid actor, DateTimeOffset now)
    {
        CheckVersion(expectedVersion);
        var entry = entries.SingleOrDefault(e => e.Id == entryId) ?? throw new FinanceRuleException("Movimiento inexistente.");
        entry.Void(reason, actor, now); Version++;
    }
    public IEnumerable<LedgerEntry> Active => entries.Where(e => e.VoidedAt is null);
    public decimal Income => Active.Where(e => e.Kind == "Payment").Sum(e => e.Amount);
    public decimal Expenses => Active.Where(e => e.Kind == "Expense").Sum(e => e.Amount);
    public decimal CashBalance => Income - Expenses;
    public PlayerBalance Balance(Guid playerId)
    {
        var paid = Active.Where(e => e.PlayerId == playerId && e.Kind == "Payment").Sum(e => e.Amount);
        var exempt = Active.Where(e => e.PlayerId == playerId && e.Kind == "Exemption").Sum(e => e.Amount);
        var remainder = EntryFee - exempt - paid;
        return new(playerId, EntryFee, paid, exempt, Math.Max(0, remainder), Math.Max(0, -remainder));
    }
    private void CheckVersion(int expected) { if (Version != expected) throw new FinanceConflictException("Los movimientos cambiaron. Recargá antes de guardar."); }
    private static void ValidateMoney(decimal value, bool zeroAllowed)
    {
        if (value < 0 || (!zeroAllowed && value == 0) || value > 1_000_000_000m || decimal.Round(value, 2) != value)
            throw new FinanceRuleException("El importe debe tener hasta dos decimales y estar entre 0 y 1.000.000.000; los movimientos deben ser positivos.");
    }
}
public sealed class LedgerEntry
{
    private LedgerEntry() { }
    internal LedgerEntry(Guid id, Guid tournamentId, string kind, Guid? playerId, decimal amount,
        string category, string description, Guid actor, DateTimeOffset at)
    { Id = id; TournamentId = tournamentId; Kind = kind; PlayerId = playerId; Amount = amount; Category = category; Description = description; ActorPlayerId = actor; At = at; }
    public Guid Id { get; private set; }
    public Guid TournamentId { get; private set; }
    public string Kind { get; private set; } = "";
    public Guid? PlayerId { get; private set; }
    public decimal Amount { get; private set; }
    public string Category { get; private set; } = "";
    public string Description { get; private set; } = "";
    public Guid ActorPlayerId { get; private set; }
    public DateTimeOffset At { get; private set; }
    public Guid? VoidedBy { get; private set; }
    public DateTimeOffset? VoidedAt { get; private set; }
    public string? VoidReason { get; private set; }
    internal void Void(string? reason, Guid actor, DateTimeOffset now)
    {
        if (VoidedAt is not null) throw new FinanceConflictException("El movimiento ya fue anulado.");
        var text = reason?.Trim() ?? "";
        if (actor == Guid.Empty || text.Length is < 1 or > 500) throw new FinanceRuleException("La anulación requiere actor y motivo de hasta 500 caracteres.");
        VoidedBy = actor; VoidedAt = now; VoidReason = text;
    }
}
public sealed record PlayerBalance(Guid PlayerId, decimal Fee, decimal Paid, decimal Exempt, decimal Due, decimal Credit);
public sealed class FinanceRuleException(string message) : Exception(message);
public sealed class FinanceConflictException(string message) : Exception(message);
