using TournamentManager.Domain.ThirdTime;
using Xunit;

namespace TournamentManager.Tests;

public sealed class ThirdTimeAccountsTests
{
    private readonly ThirdTimeEvent dinner = ThirdTimeEvent.Create(Guid.NewGuid());
    private readonly Guid owner = Guid.NewGuid(), a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid();
    private readonly DateTimeOffset now = DateTimeOffset.UtcNow;
    private int Version => dinner.Version;
    private void Attend(Guid id, bool present) =>
        dinner.Record(id, "Alex", null, null, "Unknown", present, "Asistencia", Version, owner, now);
    private GuestBalance Row(Guid id) => dinner.Accounts().Balances.Single(r => r.GuestId == id);
    private void Buy(decimal amount, Guid[]? group = null, string currency = "ars") =>
        dinner.Purchase(c, "Pizza", amount, currency, group, Version, owner, now);

    public ThirdTimeAccountsTests()
    {
        dinner.Record(null, "Cena", null, null, null, false, null, Version, owner, now);
        Attend(a, true);
        Attend(b, true);
        Attend(c, false);
    }

    [Fact]
    public void AttendanceAndExclusionsOnlyRecalculateGeneralShares()
    {
        Buy(10.01m);
        Buy(3, [c, b]);
        Assert.Equal(5.01m, Row(a).Share);
        Assert.Equal(6.5m, Row(b).Share);
        Assert.Equal(11.51m, Row(c).Balance);
        Attend(a, false);
        Assert.Equal(11.51m, Row(b).Share);
        dinner.SetExcluded(b, true, Version, owner, now);
        Assert.Equal(10.01m, dinner.Accounts().Pending);
        Assert.Empty(dinner.Accounts().Suggestions);
        Assert.Throws<ThirdTimeRuleException>(() => dinner.Transfer(b, c, 1, Version, owner, now));
        Attend(a, true);
        Assert.Equal(10.01m, Row(a).Share);
        Assert.Equal(1.5m, Row(b).Share);
        dinner.SetExcluded(b, false, Version, owner, now);
        Assert.Equal(5.01m, Row(a).Share);
        Assert.Equal(0, dinner.Accounts().Balances.Sum(x => x.Balance));
    }

    [Fact]
    public void PartialSettlementAndReversalsPreserveHistoryAndCurrency()
    {
        Buy(10);
        var purchase = dinner.Entries.Single();
        dinner.Transfer(b, c, 2, Version, owner, now);
        var payment = dinner.Entries.Last();
        Assert.Equal(-3, Row(b).Balance);
        Assert.Throws<ThirdTimeRuleException>(() => dinner.Transfer(b, c, 3.01m, Version, owner, now));
        Assert.Throws<ThirdTimeRuleException>(() => dinner.VoidEntry(payment.Id, " ", Version, owner, now));
        dinner.VoidEntry(purchase.Id, "Duplicada", Version, owner, now);
        Assert.Equal(new SuggestedTransfer(c, b, 2), Assert.Single(dinner.Accounts().Suggestions));
        Assert.Throws<ThirdTimeRuleException>(() => Buy(1, null, "USD"));
        Assert.Throws<ThirdTimeRuleException>(() => dinner.VoidEntry(purchase.Id, "Otra", Version, owner, now));
        dinner.VoidEntry(payment.Id, "Reversión", Version, owner, now);
        Assert.Empty(dinner.Accounts().Suggestions);
        Assert.Equal("ARS", dinner.Accounts().Currency);
        Assert.Equal(4, dinner.Entries.Count);
    }

    [Fact]
    public void InvalidAmountsParticipantsAndVersionsDoNotChangeEvent()
    {
        var version = Version;
        Assert.Throws<ThirdTimeRuleException>(() => Buy(0));
        Assert.Throws<ThirdTimeRuleException>(() => Buy(0.001m));
        Assert.Throws<ThirdTimeRuleException>(() => Buy(2, []));
        Assert.Throws<ThirdTimeRuleException>(() => Buy(2, [a, a]));
        Assert.Throws<ThirdTimeRuleException>(() => Buy(2, [Guid.NewGuid()]));
        Assert.Throws<ThirdTimeConflictException>(() => dinner.SetExcluded(a, true, version - 1, owner, now));
        Assert.Equal(version, Version);
    }

    [Fact]
    public void SuggestionsSettleMultipleCreditorsToTheCent()
    {
        Buy(10.01m);
        dinner.Purchase(a, "Bebidas", 10, "ARS", [b], Version, owner, now);
        var suggestions = dinner.Accounts().Suggestions;
        Assert.Equal(2, suggestions.Length);
        foreach (var s in suggestions) dinner.Transfer(s.From, s.To, s.Amount, Version, owner, now);
        Assert.All(dinner.Accounts().Balances, row => Assert.Equal(0, row.Balance));
    }
}
