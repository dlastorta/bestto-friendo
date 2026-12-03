using TournamentManager.Domain.Decks;
using TournamentManager.Domain.Games;
using TournamentManager.Domain.Tournaments;
using Xunit;

namespace TournamentManager.Tests;

public sealed class MetagameTests
{
    [Fact]
    public void RegeneratedAndPendingMatchesDoNotContributeAndByeDoesNotInventAnOpponent()
    {
        var now = DateTimeOffset.UtcNow;
        var t = Tournament.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), "Copa");
        t.ConfigureRules(3, 1, 0, true, 3, [], 0); t.Start(3, 3, 1, 0, now);
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        var old = SwissRound.Generate(t, 1, players, [], [], players, t.OrganizerPlayerId, now);
        old.Matches[0].RecordResult(t, "PlayerOneWin", "Played", null, 0, t.OrganizerPlayerId, now);
        var next = SwissRound.Regenerate(t, 1, t.MatchesVersion, t.ResultsVersion, t.LifecycleVersion, "Rehacer", players,
            old.Matches, [old.Bye!], [old.Audit], players.Reverse().ToArray(), t.OrganizerPlayerId, now);
        var entries = players.Select(p => new ClassifiedParticipant(p, null, null, null, null)).ToArray();
        var row = Assert.Single(Assert.Single(Metagame.Calculate(entries, [.. old.Matches, .. next.Matches], t.StartedRules!)).Archetypes);
        Assert.Equal(3, row.Registrations); Assert.Equal(0, row.Played); Assert.Equal(0, row.Points);
    }

    [Fact]
    public void ClassificationValidatesScopeAndSnapshotDoesNotFollowLibraryEdits()
    {
        var game = Game.Create("Juego", ["Azul"], 1, 1);
        var format = GameFormat.Create(game.Id, "Estándar");
        var archetype = GameArchetype.Create(game.Id, format, "Control");
        Assert.Throws<GameRuleViolationException>(() => GameArchetype.Create(Guid.NewGuid(), format, "Control"));
        Assert.Throws<GameRuleViolationException>(() => new DeckClassification(game.Id, null, archetype));
        var classification = new DeckClassification(game.Id, format, archetype);
        var player = Guid.NewGuid();
        var deck = Deck.Create(player, game, "Mazo", "privado", game.Factions.Select(f => f.Id), classification);
        var t = Tournament.CreateDraft(player, game.Id, "Copa");
        var r = TournamentRegistration.Create(t, player, DateTimeOffset.UtcNow);
        r.Present(t, deck, deck.Version, DateTimeOffset.UtcNow);
        deck.Edit(game, "Otro nombre", "otra lista", game.Factions.Select(f => f.Id), deck.Version);
        Assert.Null(deck.CurrentRevision.ArchetypeId);
        Assert.Equal(archetype.Id, r.Snapshot!.ArchetypeId);
        Assert.Equal("Estándar", r.Snapshot.FormatName);
        Assert.Equal("Control", r.Snapshot.ArchetypeName);
    }

    [Fact]
    public void PerformanceUsesHistoricalPointsAndCountsMirrorsFromEachParticipantPerspective()
    {
        var t = Tournament.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), "Copa");
        t.ConfigureRules(9, 4, 2, false, 0, [], 0); t.Start(2, 2, 1, 0, DateTimeOffset.UtcNow);
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        var round = SwissRound.Generate(t, 1, players, [], [], players, t.OrganizerPlayerId, DateTimeOffset.UtcNow);
        var match = round.Matches[0];
        match.RecordResult(t, "PlayerOneWin", "Played", null, 0, t.OrganizerPlayerId, DateTimeOffset.UtcNow);
        var archetype = Guid.NewGuid();
        ClassifiedParticipant[] entries = players.Select(p => new ClassifiedParticipant(p, null, null, archetype, "Control")).ToArray();
        var result = Assert.Single(Assert.Single(Metagame.Calculate(entries, round.Matches, t.StartedRules!)).Archetypes);
        Assert.Equal(1, result.Wins); Assert.Equal(1, result.Losses); Assert.Equal(11, result.Points);
        Assert.Equal(100, result.Popularity); Assert.Equal(2, result.Registrations);
        match.RecordResult(t, "Draw", "Played", "Corregir", 1, t.OrganizerPlayerId, DateTimeOffset.UtcNow);
        result = Assert.Single(Assert.Single(Metagame.Calculate(entries, round.Matches, t.StartedRules!)).Archetypes);
        Assert.Equal(2, result.Draws); Assert.Equal(8, result.Points); Assert.Equal(0, result.Wins);
        match.RecordResult(t, "PlayerOneWin", "Forfeit", "No jugada", 2, t.OrganizerPlayerId, DateTimeOffset.UtcNow);
        result = Assert.Single(Assert.Single(Metagame.Calculate(entries, round.Matches, t.StartedRules!)).Archetypes);
        Assert.Equal(0, result.Played); Assert.Equal(0, result.Points);
    }

    [Fact]
    public void PopularitySeparatesFormatsAndIncludesUnclassifiedWithoutInventingMatches()
    {
        var t = Tournament.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), "Copa");
        t.ConfigureRules(3, 1, 0, true, 3, [], 0); t.Start(3, 3, 1, 0, DateTimeOffset.UtcNow);
        var format = Guid.NewGuid();
        ClassifiedParticipant[] entries = [new(Guid.NewGuid(), null, null, null, null),
            new(Guid.NewGuid(), format, "Estándar", null, null), new(Guid.NewGuid(), format, "Estándar", Guid.NewGuid(), "Control")];
        var data = Metagame.Calculate(entries, [], t.StartedRules!);
        Assert.Equal(2, data.Count);
        Assert.Equal(100, Assert.Single(data.Single(f => f.FormatId is null).Archetypes).Popularity);
        Assert.All(data.Single(f => f.FormatId == format).Archetypes, a => { Assert.Equal(50, a.Popularity); Assert.Equal(0, a.Played); });
        Assert.Empty(Metagame.Calculate([], [], t.StartedRules!));
    }
}
