using TournamentManager.Domain.Clients;
using TournamentManager.Domain.ThirdTime;
using Xunit;

namespace TournamentManager.Tests;

public sealed class ThirdTimeTests
{
    private readonly Guid actor = Guid.NewGuid();
    private readonly DateTimeOffset now = DateTimeOffset.Parse("2026-12-12T18:00:00Z");
    private ThirdTimeEvent Event()
    {
        var value = ThirdTimeEvent.Create(Guid.NewGuid());
        value.Record(null, "Cena", "Club", now, null, false, null, 0, actor, now);
        return value;
    }
    [Fact]
    public void EventAndGuestCorrectionsPreserveEveryRevisionAndAttendanceIsIndependent()
    {
        var value = Event(); var guest = Guid.NewGuid();
        value.Record(guest, "Ana", null, null, "No", false, null, 1, actor, now);
        value.Record(guest, "Ana", null, null, "No", true, "Vino de todos modos", 2, actor, now.AddHours(1));
        value.Record(null, "Cena nueva", "Otro club", null, null, false, "Cambio de sede", 3, actor, now.AddHours(2));
        Assert.Equal(4, value.Version);
        Assert.Equal(4, value.Revisions.Count);
        Assert.Equal("Club", value.Revisions.First().Place);
        Assert.False(value.Revisions.ElementAt(1).Attended);
        Assert.True(value.Revisions.ElementAt(2).Attended);
        Assert.Equal("No", value.Revisions.ElementAt(2).Response);
        Assert.All(value.Revisions, r => Assert.Equal(actor, r.ActorPlayerId));
    }
    [Theory]
    [InlineData("Yes")]
    [InlineData("No")]
    [InlineData("Unknown")]
    [InlineData("NoAnswer")]
    public void GuestsNeedNoAccountAndMayShareNames(string response)
    {
        var value = Event();
        value.Record(Guid.NewGuid(), "Invitado", null, null, response, false, null, 1, actor, now);
        value.Record(Guid.NewGuid(), "Invitado", null, null, response, false, null, 2, actor, now);
        Assert.Equal(2, value.Revisions.Where(r => r.GuestId is not null).Select(r => r.GuestId).Distinct().Count());
    }
    [Fact]
    public void InvalidOrStaleChangesDoNotMutateHistory()
    {
        var value = Event();
        Assert.Throws<ThirdTimeConflictException>(() => value.Record(null, "Otra", null, null, null, false, "Cambio", 0, actor, now));
        Assert.Throws<ThirdTimeRuleException>(() => value.Record(null, "Otra", null, null, null, false, "", 1, actor, now));
        Assert.Throws<ThirdTimeRuleException>(() => value.Record(Guid.NewGuid(), "Ana", null, null, "Invalid", false, null, 1, actor, now));
        Assert.Throws<ThirdTimeRuleException>(() => value.Record(Guid.NewGuid(), " ", null, null, "Yes", false, null, 1, actor, now));
        Assert.Single(value.Revisions); Assert.Equal(1, value.Version);
        var empty = ThirdTimeEvent.Create(Guid.NewGuid());
        Assert.Throws<ThirdTimeRuleException>(() => empty.Record(Guid.NewGuid(), "Ana", null, null, "Yes", false, null, 0, actor, now));
        Assert.Empty(empty.Revisions);
    }
    [Fact]
    public void ModuleTogglesAreIndependentAndAuditedWithSharedConcurrencyVersion()
    {
        var client = Client.Create("Empresa", "https://example.test", "Client_example");
        client.SetFinance(true, 0, actor, now);
        client.SetThirdTime(true, 1, actor, now);
        client.SetThirdTime(false, 2, actor, now);
        Assert.True(client.FinanceEnabled); Assert.False(client.ThirdTimeEnabled);
        Assert.Equal(new[] { "Finance", "ThirdTime", "ThirdTime" }, client.Changes.Select(c => c.Module));
        Assert.Throws<ClientConflictException>(() => client.SetThirdTime(true, 1, actor, now));
        Assert.Equal(3, client.Version);
    }
}
