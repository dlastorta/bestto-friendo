using TournamentManager.Domain.Finance;
using Xunit;

namespace TournamentManager.Tests;

public sealed class FinanceTests
{
    private readonly Guid player = Guid.NewGuid();
    private readonly Guid actor = Guid.NewGuid();
    private readonly DateTimeOffset now = DateTimeOffset.Parse("2026-12-07T12:00:00Z");
    private LedgerEntry Add(TournamentLedger ledger, string kind, decimal amount) =>
        ledger.Add(kind, kind == "Expense" ? null : player, amount, "Local", "Movimiento", ledger.Version, actor, now);

    [Fact]
    public void PartialPaymentsAndExemptionsSeparateDebtFromCashAndCredit()
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ars", 100);
        Add(ledger, "Payment", 40);
        Add(ledger, "Exemption", 30);
        Assert.Equal(30, ledger.Balance(player).Due);
        Assert.Equal(40, ledger.Income);
        Add(ledger, "Payment", 50);
        Add(ledger, "Expense", 15);
        Assert.Equal(0, ledger.Balance(player).Due);
        Assert.Equal(20, ledger.Balance(player).Credit);
        Assert.Equal(75, ledger.CashBalance);
        Assert.Equal("ARS", ledger.Currency);
    }

    [Fact]
    public void VoidingPreservesOriginalAndNeverUnlocksCurrencyOrFee()
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 100);
        var entry = Add(ledger, "Payment", 100);
        var correctionActor = Guid.NewGuid();
        ledger.Void(entry.Id, "Duplicado", ledger.Version, correctionActor, now.AddHours(1));
        Assert.Equal(100, ledger.Balance(player).Due);
        Assert.Equal(0, ledger.Income);
        Assert.Equal(100, Assert.Single(ledger.Entries).Amount);
        Assert.Equal(actor, entry.ActorPlayerId);
        Assert.Equal(now, entry.At);
        Assert.Equal(correctionActor, entry.VoidedBy);
        Assert.Equal("Duplicado", entry.VoidReason);
        Assert.Throws<FinanceRuleException>(() => ledger.Configure("USD", 1, ledger.Version));
        Assert.Throws<FinanceConflictException>(() => ledger.Void(entry.Id, "Otra vez", ledger.Version, actor, now));
    }

    [Fact]
    public void StaleVersionCannotAddOrVoidMovements()
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 100);
        var version = ledger.Version;
        var entry = Add(ledger, "Payment", 10);
        Assert.Throws<FinanceConflictException>(() => ledger.Add("Payment", player, 10, "", "Pago", version, actor, now));
        Assert.Throws<FinanceConflictException>(() => ledger.Void(entry.Id, "Error", version, actor, now));
        Assert.Null(entry.VoidedAt);
        Assert.Single(ledger.Entries);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(0.001)]
    [InlineData(1000000001)]
    public void InvalidAmountsLeaveLedgerUnchanged(decimal amount)
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 100);
        Assert.Throws<FinanceRuleException>(() => Add(ledger, "Payment", amount));
        Assert.Empty(ledger.Entries);
        Assert.Equal(1, ledger.Version);
    }

    [Fact]
    public void ExemptionsCannotExceedFeeAndVoidingRestoresAvailableExemption()
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 100);
        var entry = Add(ledger, "Exemption", 100);
        Assert.Throws<FinanceRuleException>(() => Add(ledger, "Exemption", 1));
        ledger.Void(entry.Id, "Corregir importe", ledger.Version, actor, now);
        Add(ledger, "Exemption", 80);
        Assert.Equal(20, ledger.Balance(player).Due);
        Assert.Equal(0, ledger.Income);
    }

    [Fact]
    public void VoidRequiresReasonAndActorWithoutChangingTotals()
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 100);
        var entry = Add(ledger, "Payment", 25);
        Assert.Throws<FinanceRuleException>(() => ledger.Void(entry.Id, " ", ledger.Version, actor, now));
        Assert.Throws<FinanceRuleException>(() => ledger.Void(entry.Id, "Error", ledger.Version, Guid.Empty, now));
        Assert.Equal(25, ledger.Income);
        Assert.Null(entry.VoidedAt);
    }
}
