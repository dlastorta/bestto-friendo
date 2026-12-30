namespace TournamentManager.Domain.ThirdTime;

public sealed record ThirdTimeEntry(Guid Id, Guid TournamentId, int Number, string Kind,
    Guid GuestId, Guid? RecipientId, decimal Amount, string Currency, string Detail,
    Guid[]? Participants, Guid? Voids, Guid ActorPlayerId, DateTimeOffset At);

public sealed record GuestBalance(Guid GuestId, bool Excluded, decimal Paid, decimal Share, decimal Sent,
    decimal Received)
{
    public decimal Balance => Paid - Share + Sent - Received;
}
public sealed record SuggestedTransfer(Guid From, Guid To, decimal Amount);
public sealed record ThirdTimeAccounts(string? Currency, decimal Total, decimal Pending,
    GuestBalance[] Balances, SuggestedTransfer[] Suggestions, ThirdTimeEntry[] Entries);

public sealed partial class ThirdTimeEvent
{
    private readonly List<ThirdTimeEntry> entries = [];
    public IReadOnlyCollection<ThirdTimeEntry> Entries => entries.AsReadOnly();

    private void Check(int version, Guid actor, Guid guest)
    {
        if (Version != version) throw new ThirdTimeConflictException();
        if (actor == Guid.Empty || !revisions.Any(r => r.GuestId == guest))
            throw new ThirdTimeRuleException("Elegí un invitado del evento.");
    }

    private static void ValidateAmount(decimal amount)
    {
        if (amount <= 0 || amount > 999999999999.99m || decimal.Round(amount, 2) != amount)
            throw new ThirdTimeRuleException("Ingresá un importe positivo de hasta 12 enteros y dos decimales.");
    }

    private string? Currency => entries.FirstOrDefault(e => e.Kind == "Purchase")?.Currency;

    public void Purchase(Guid payer, string? detail, decimal amount, string? currency, Guid[]? participants,
        int version, Guid actor, DateTimeOffset now)
    {
        Check(version, actor, payer);
        ValidateAmount(amount);
        var code = currency?.Trim().ToUpperInvariant();
        if (code is not { Length: 3 } || !code.All(char.IsAsciiLetter) || Currency is { } fixedCode && fixedCode != code)
            throw new ThirdTimeRuleException("Usá una moneda de tres letras. Queda fija desde la primera compra.");
        if (string.IsNullOrWhiteSpace(detail) || detail.Trim().Length > 120)
            throw new ThirdTimeRuleException("Ingresá un concepto de hasta 120 caracteres.");
        if (participants != null)
        {
            var guests = revisions.Select(r => r.GuestId).ToHashSet();
            if (participants.Length == 0 || participants.Distinct().Count() != participants.Length ||
                participants.Any(id => !guests.Contains(id)))
                throw new ThirdTimeRuleException("Elegí al menos un invitado del evento sin repetir.");
        }
        entries.Add(new(Guid.NewGuid(), TournamentId, ++Version, "Purchase", payer, null, amount, code,
            detail.Trim(), participants?.ToArray(), null, actor, now));
    }

    public void SetExcluded(Guid guest, bool excluded, int version, Guid actor, DateTimeOffset now)
    {
        Check(version, actor, guest);
        if (Accounts().Balances.Single(b => b.GuestId == guest).Excluded == excluded)
            throw new ThirdTimeRuleException("El invitado ya tiene esa condición.");
        entries.Add(new(Guid.NewGuid(), TournamentId, ++Version, excluded ? "Exclude" : "Include",
            guest, null, 0, "", "", null, null, actor, now));
    }

    public void Transfer(Guid from, Guid to, decimal amount, int version, Guid actor, DateTimeOffset now)
    {
        Check(version, actor, from);
        Check(version, actor, to);
        ValidateAmount(amount);
        var accounts = Accounts();
        if (accounts.Pending != 0 || from == to || -accounts.Balances.Single(b => b.GuestId == from).Balance < amount ||
            accounts.Balances.Single(b => b.GuestId == to).Balance < amount)
            throw new ThirdTimeRuleException("Revisá el reparto, la deuda y el crédito disponibles.");
        entries.Add(new(Guid.NewGuid(), TournamentId, ++Version, "Transfer", from, to, amount, Currency!,
            "", null, null, actor, now));
    }

    public void VoidEntry(Guid id, string? reason, int version, Guid actor, DateTimeOffset now)
    {
        if (Version != version) throw new ThirdTimeConflictException();
        var entry = entries.SingleOrDefault(e => e.Id == id);
        if (entry is null || entry.Kind is not ("Purchase" or "Transfer") || entries.Any(e => e.Voids == id))
            throw new ThirdTimeRuleException("La operación no existe o ya fue anulada.");
        Check(version, actor, entry.GuestId);
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
            throw new ThirdTimeRuleException("Ingresá el motivo de anulación de hasta 500 caracteres.");
        entries.Add(new(Guid.NewGuid(), TournamentId, ++Version, "Void", entry.GuestId, null, 0,
            entry.Currency, reason.Trim(), null, id, actor, now));
    }

    public ThirdTimeAccounts Accounts()
    {
        var history = entries.OrderByDescending(e => e.Number).ToArray();
        var excluded = history.Where(e => e.Kind is "Exclude" or "Include").DistinctBy(e => e.GuestId)
            .Where(e => e.Kind == "Exclude").Select(e => e.GuestId).ToHashSet();
        var guests = revisions.Where(r => r.GuestId.HasValue).OrderBy(r => r.Number)
            .GroupBy(r => r.GuestId!.Value).Select(g => g.Last()).ToArray();
        var ids = guests.Select(g => g.GuestId!.Value).ToArray();
        var general = guests.Where(g => g.Attended && !excluded.Contains(g.GuestId!.Value))
            .Select(g => g.GuestId!.Value).ToArray();
        var balances = ids.ToDictionary(id => id, id => new GuestBalance(id, excluded.Contains(id), 0, 0, 0, 0));
        var voided = history.Where(e => e.Voids.HasValue).Select(e => e.Voids!.Value).ToHashSet();
        decimal total = 0, pending = 0;
        foreach (var entry in history.Where(e => !voided.Contains(e.Id)))
        {
            var payer = balances[entry.GuestId];
            if (entry.Kind == "Transfer")
            {
                var recipient = balances[entry.RecipientId!.Value];
                balances[payer.GuestId] = payer with { Sent = payer.Sent + entry.Amount };
                balances[recipient.GuestId] = recipient with { Received = recipient.Received + entry.Amount };
            }
            if (entry.Kind != "Purchase") continue;
            total += entry.Amount;
            balances[payer.GuestId] = payer with { Paid = payer.Paid + entry.Amount };
            var group = entry.Participants is null ? general : ids.Intersect(entry.Participants).ToArray();
            if (group.Length == 0) { pending += entry.Amount; continue; }
            var cents = (long)(entry.Amount * 100);
            var share = Math.DivRem(cents, group.Length, out var remainder);
            foreach (var id in group)
            {
                var guest = balances[id];
                balances[id] = guest with { Share = guest.Share + (share + (remainder-- > 0 ? 1 : 0)) / 100m };
            }
        }
        var rows = ids.Select(id => balances[id]).ToArray();
        return new(Currency, total, pending, rows, pending == 0 ? Suggest(rows) : [], history);
    }

    private static SuggestedTransfer[] Suggest(GuestBalance[] rows)
    {
        var result = new List<SuggestedTransfer>();
        var creditors = rows.Where(r => r.Balance > 0).OrderByDescending(r => r.Balance).ToArray();
        int index = 0;
        decimal credit = 0;
        foreach (var debtor in rows.Where(r => r.Balance < 0).OrderBy(r => r.Balance))
        {
            var debt = -debtor.Balance;
            while (debt > 0)
            {
                if (credit == 0) credit = creditors[index].Balance;
                var amount = Math.Min(credit, debt);
                result.Add(new(debtor.GuestId, creditors[index].GuestId, amount));
                debt -= amount;
                credit -= amount;
                if (credit == 0) index++;
            }
        }
        return result.ToArray();
    }
}
