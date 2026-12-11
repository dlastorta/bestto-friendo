using TournamentManager.Domain.Finance;
using Xunit;

namespace TournamentManager.Tests;

public sealed class BudgetTests
{
    private readonly Guid actor = Guid.NewGuid();
    private readonly DateTimeOffset at = DateTimeOffset.Parse("2026-12-11T12:00:00Z");
    private void Save(TournamentLedger ledger, decimal amount, int players = 3, decimal reserve = 10) =>
        ledger.SaveBudget([new("Local", amount)], players, reserve, "Ajuste de estimación", ledger.Version, actor, at);

    [Theory]
    [InlineData(0, 3, 0)]
    [InlineData(100, 4, 25)]
    [InlineData(100, 3, 33.34)]
    [InlineData(0.01, 3, 0.01)]
    public void SuggestionNeverRoundsBelowTheRequiredAmount(decimal total, int count, decimal expected)
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 10);
        Save(ledger, total, count, 0);
        Assert.Equal(expected, ledger.CurrentBudget!.SuggestedEntryFee);
    }

    [Fact]
    public void OversizedSuggestedPriceCannotChangeFeeOrAppendApplicationHistory()
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 10);
        Save(ledger, 1_000_000_000, 1, 100);
        Assert.Throws<FinanceRuleException>(() => ledger.ApplyBudgetPrice(1, ledger.Version, actor, at));
        Assert.Equal(10, ledger.EntryFee);
        Assert.Single(ledger.Budgets);
    }

    [Fact]
    public void SuggestionRoundsUpAndOnlyExplicitApplicationChangesFee()
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 15);
        Save(ledger, 100);
        Assert.Equal(36.67m, ledger.CurrentBudget!.SuggestedEntryFee);
        Assert.Equal(15, ledger.EntryFee);
        Assert.Equal(0, ledger.CashBalance);
        ledger.ApplyBudgetPrice(ledger.CurrentBudget.Revision, ledger.Version, actor, at);
        Assert.Equal(36.67m, ledger.EntryFee);
        Assert.Equal(15, ledger.CurrentBudget!.PreviousEntryFee);
        Assert.Equal(36.67m, ledger.CurrentBudget.AppliedEntryFee);
        Assert.Null(ledger.Budgets.First().AppliedEntryFee);
        Assert.All(ledger.Budgets, b => Assert.Equal(actor, b.ActorPlayerId));
        Assert.Empty(ledger.Entries);
    }

    [Fact]
    public void ZeroEstimateHasNoSuggestionAndCannotBeApplied()
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 20);
        Save(ledger, 100, 0);
        Assert.Null(ledger.CurrentBudget!.SuggestedEntryFee);
        Assert.Throws<FinanceRuleException>(() => ledger.ApplyBudgetPrice(1, ledger.Version, actor, at));
        Assert.Equal(20, ledger.EntryFee);
        Assert.Single(ledger.Budgets);
    }

    [Fact]
    public void RevisedBudgetsAfterMovementNeverAlterFrozenPriceEvenAfterVoid()
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 100);
        var player = Guid.NewGuid();
        Save(ledger, 300);
        var payment = ledger.Add("Payment", player, 40, "", "Pago", ledger.Version, actor, at);
        Save(ledger, 900);
        Assert.Equal(330, ledger.CurrentBudget!.SuggestedEntryFee);
        Assert.Equal(60, ledger.Balance(player).Due);
        Assert.Throws<FinanceRuleException>(() => ledger.ApplyBudgetPrice(2, ledger.Version, actor, at));
        ledger.Void(payment.Id, "Error", ledger.Version, actor, at);
        Assert.Throws<FinanceRuleException>(() => ledger.ApplyBudgetPrice(2, ledger.Version, actor, at));
        Assert.Equal(100, ledger.EntryFee);
        Assert.Equal(300, ledger.Budgets.First().Total);
    }

    [Fact]
    public void CurrencyChangesPreserveHistoryWithoutConvertingOldBudget()
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 10);
        Save(ledger, 200);
        ledger.Configure("USD", 5, ledger.Version);
        Assert.Null(ledger.CurrentBudget);
        Assert.Equal("ARS", Assert.Single(ledger.Budgets).Currency);
        Assert.Throws<FinanceRuleException>(() => ledger.ApplyBudgetPrice(1, ledger.Version, actor, at));
        Save(ledger, 30);
        Assert.Equal("USD", ledger.CurrentBudget!.Currency);
        Assert.Equal(200, ledger.Budgets.First().Total);
    }

    [Fact]
    public void StaleApplicationOrSaveCannotOverwriteNewerBudget()
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 10);
        Save(ledger, 200);
        var oldVersion = ledger.Version;
        Save(ledger, 400);
        Assert.Throws<FinanceConflictException>(() => ledger.ApplyBudgetPrice(1, oldVersion, actor, at));
        Assert.Throws<FinanceConflictException>(() => ledger.ApplyBudgetPrice(1, ledger.Version, actor, at));
        Assert.Throws<FinanceConflictException>(() => ledger.SaveBudget([new("Local", 1)], 10, 0, "Cambio", oldVersion, actor, at));
        Assert.Equal(400, ledger.CurrentBudget!.Total);
        Assert.Equal(10, ledger.EntryFee);
    }

    [Theory]
    [InlineData(-1, 10, 0)]
    [InlineData(0.001, 10, 0)]
    [InlineData(1000000001, 10, 0)]
    [InlineData(100, -1, 0)]
    [InlineData(100, 1000001, 0)]
    [InlineData(100, 10, -1)]
    [InlineData(100, 10, 101)]
    [InlineData(100, 10, 0.001)]
    public void InvalidEstimatesLeaveLedgerUnchanged(decimal amount, int count, decimal reserve)
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 10);
        Assert.Throws<FinanceRuleException>(() => Save(ledger, amount, count, reserve));
        Assert.Empty(ledger.Budgets);
        Assert.Equal(10, ledger.EntryFee);
    }

    [Fact]
    public void RejectsDuplicateCategoriesMissingReasonAndExcessiveTotal()
    {
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 10);
        Assert.Throws<FinanceRuleException>(() => ledger.SaveBudget([new("Local", 1), new(" LOCAL ", 2)], 10, 0, "", ledger.Version, actor, at));
        Assert.Throws<FinanceRuleException>(() => ledger.SaveBudget([new("Local", 1_000_000_000), new("Premios", 1)], 10, 0, "", ledger.Version, actor, at));
        Save(ledger, 100);
        Assert.Throws<FinanceRuleException>(() => ledger.SaveBudget([new("Local", 200)], 10, 0, " ", ledger.Version, actor, at));
        Assert.Single(ledger.Budgets);
    }
}
