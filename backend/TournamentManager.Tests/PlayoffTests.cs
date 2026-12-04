using TournamentManager.Domain.Tournaments;
using Xunit;

namespace TournamentManager.Tests;

public sealed class PlayoffTests
{
    internal static (Tournament T, Guid[] Players, TournamentMatch[] Matches) Ready(int count = 10)
    {
        var players = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();
        var t = Tournament.CreateDraft(players[0], Guid.NewGuid(), "Top 8");
        t.ConfigureRules(3, 1, 0, true, 3, ["Buchholz", "OMWPercentage"], 0);
        t.Start(count, count, 1, 0, DateTimeOffset.UtcNow);
        var round = SwissRound.Generate(t, 1, players, [], [], players, players[0], DateTimeOffset.UtcNow);
        foreach (var m in round.Matches) m.RecordResult(t, "Draw", "Played", null, 0, players[0], DateTimeOffset.UtcNow);
        return (t, players, round.Matches.ToArray());
    }

    internal static void Generate(Tournament t, Guid[] p, TournamentMatch[] m, string? reason = null) =>
        t.GeneratePlayoff(p, m, [], p, reason, t.LifecycleVersion, t.MatchesVersion, t.ResultsVersion, p[0], DateTimeOffset.UtcNow);
    internal static void Start(Tournament t) => t.StartPlayoff(t.LifecycleVersion, t.MatchesVersion, t.ResultsVersion, t.OrganizerPlayerId, DateTimeOffset.UtcNow);
    internal static void Advance(Tournament t) => t.AdvancePlayoff(t.LifecycleVersion, t.MatchesVersion, t.ResultsVersion, t.OrganizerPlayerId, DateTimeOffset.UtcNow);
    internal static void Result(Tournament t, PlayoffMatch m, string outcome = "PlayerOneWin", string? reason = null) =>
        t.RecordPlayoffResult(m.Id, outcome, "Played", reason, m.Version, t.LifecycleVersion, t.MatchesVersion, t.ResultsVersion, t.OrganizerPlayerId, DateTimeOffset.UtcNow);

    [Fact]
    public void AuditedDrawBreaksOnlyResidualTies_AndFixedSeedsBuildTheBracket()
    {
        var (t, p, m) = Ready(); Generate(t, p, m);
        var b = t.CurrentPlayoff!;
        Assert.Equal(p, b.SeedOrder); Assert.All(b.SourcePositions, rank => Assert.Equal(1, rank));
        Assert.Equal(new[] { (p[0], p[7]), (p[3], p[4]), (p[1], p[6]), (p[2], p[5]) },
            b.Matches.Select(x => (x.PlayerOneId, x.PlayerTwoId)));
        Assert.Equal(p[0], b.ActorPlayerId); Assert.Equal(1, b.AlgorithmVersion);
        Assert.All(TournamentStandings.Calculate(p, m, t.StartedRules!), s => Assert.Equal(1, s.Position));
        m[0].RecordResult(t, "PlayerTwoWin", "Played", "Corrección", 1, p[0], DateTimeOffset.UtcNow);
        Assert.Throws<TournamentConflictException>(() => Start(t));
        Generate(t, p, m, "Clasificación corregida");
        Assert.Equal(2, t.Playoffs.Count); Assert.Same(b, t.Playoffs.First());
        Assert.Equal(m[0].PlayerTwoId, t.CurrentPlayoff!.SeedOrder[0]);
        Assert.Throws<TournamentConflictException>(() => SwissRound.Generate(t, 2, p, m, [], p, p[0], DateTimeOffset.UtcNow));
        Start(t);
        Assert.Throws<TournamentConflictException>(() => Generate(t, p, m, "No permitido"));
    }

    [Fact]
    public void AdvanceRequiresWinners_AndLocksOnlyWinnerChangesInPreviousStages()
    {
        var (t, p, m) = Ready(); Generate(t, p, m); var b = t.CurrentPlayoff!;
        Assert.Throws<TournamentConflictException>(() => Result(t, b.Matches.First()));
        Start(t); Assert.Throws<TournamentConflictException>(() => Advance(t));
        Assert.Throws<TournamentRuleViolationException>(() => Result(t, b.Matches.First(), "Draw"));
        foreach (var game in b.Matches.ToArray()) Result(t, game);
        var first = b.Matches.First(); Result(t, first, "PlayerTwoWin", "Ganador corregido");
        Advance(t);
        var semi = b.Matches.Where(g => g.Stage == 2).OrderBy(g => g.Slot).ToArray();
        Assert.Equal(first.PlayerTwoId, semi[0].PlayerOneId);
        Assert.Throws<TournamentConflictException>(() => Result(t, first, "PlayerOneWin", "Demasiado tarde"));
        Result(t, first, "PlayerTwoWin", "Mismo ganador, aclaración");
        foreach (var game in semi) Result(t, game);
        Advance(t); var final = Assert.Single(b.Matches, g => g.Stage == 3);
        Assert.Equal(semi[0].PlayerOneId, final.PlayerOneId); Assert.Equal(semi[1].PlayerOneId, final.PlayerTwoId);
        Assert.Throws<TournamentConflictException>(() => t.Finish(p, m, [], t.LifecycleVersion, t.MatchesVersion, t.ResultsVersion, p[0], DateTimeOffset.UtcNow));
        Result(t, final);
        t.Finish(p, m, [], t.LifecycleVersion, t.MatchesVersion, t.ResultsVersion, p[0], DateTimeOffset.UtcNow);
        Assert.Equal(7, t.Lifecycle.Single().PlayoffResultNumbers.Count);
        t.SetPublication(true, t.PublicationVersion, t.LifecycleVersion, DateTimeOffset.UtcNow);
        t.Reopen("Corregir final", t.LifecycleVersion, p[0], DateTimeOffset.UtcNow);
        Assert.Null(t.PublishedAt);
        Result(t, final, "PlayerTwoWin", "Final corregida");
        Assert.Throws<TournamentConflictException>(() => Advance(t));
        t.Finish(p, m, [], t.LifecycleVersion, t.MatchesVersion, t.ResultsVersion, p[0], DateTimeOffset.UtcNow);
        Assert.Equal(final.PlayerTwoId, b.ChampionId);
        var firstClosure = t.Lifecycle.First();
        var finalIndex = firstClosure.PlayoffMatchIds.ToList().IndexOf(final.Id);
        Assert.Equal(1, firstClosure.PlayoffResultNumbers[finalIndex]);
        Assert.Null(t.PublishedAt);
        Assert.All(TournamentStandings.Calculate(p, m, t.StartedRules!), s => Assert.Equal(1, s.Points));
    }

    [Fact]
    public void GenerationRejectsIncompleteSmallStaleAndUnauditedInputs()
    {
        var (t, p, m) = Ready(6);
        Assert.Throws<TournamentRuleViolationException>(() => Generate(t, p, m));
        (t, p, m) = Ready();
        Assert.Throws<TournamentConflictException>(() => Generate(t, p, m.Skip(1).ToArray()));
        Assert.Throws<TournamentRuleViolationException>(() => t.GeneratePlayoff(p, m, [], p.Take(8).ToArray(), null,
            t.LifecycleVersion, t.MatchesVersion, t.ResultsVersion, p[0], DateTimeOffset.UtcNow));
        Generate(t, p, m);
        Assert.Throws<TournamentRuleViolationException>(() => Generate(t, p, m));
        Assert.Throws<TournamentConflictException>(() => t.StartPlayoff(0, 0, 0, p[0], DateTimeOffset.UtcNow));
    }
}
