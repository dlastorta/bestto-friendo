using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using TournamentManager.Application.Features.Tournaments;
using TournamentManager.Domain.Tournaments;
using Xunit;

namespace TournamentManager.Tests;

public sealed class WithdrawalTests
{
    [Fact]
    public void WithdrawalPreservesRoundAndStandingsAndChangesNextBye()
    {
        var (t, players, games) = PlayoffTests.Ready(6);
        var now = DateTimeOffset.UtcNow;
        var owner = t.OrganizerPlayerId;
        var retired = players[1];
        t.ChangeWithdrawal(retired, 1, false, null, t.MatchesVersion, players, games, [], owner, now);
        Assert.Throws<TournamentConflictException>(() =>
            TournamentMatch.Create(t, 2, retired, players[4], players, games, owner, now, []));
        Assert.Throws<TournamentConflictException>(() =>
            TournamentBye.Assign(t, 2, retired, players, games, [], owner, now));
        var second = SwissRound.Generate(t, 2, players, games, [], [], owner, now);
        Assert.DoesNotContain(retired, second.Audit.ParticipantOrder);
        Assert.NotNull(second.Bye);
        Assert.NotEqual(retired, second.Bye.PlayerId);
        var all = games.Concat(second.Matches).ToArray();
        Assert.Throws<TournamentConflictException>(() =>
            t.ChangeWithdrawal(retired, 1, true, "Error", t.MatchesVersion, players, all, [second.Bye], owner, now));
        foreach (var game in second.Matches) game.RecordResult(t, "Draw", "Played", null, 0, owner, now);
        var standings = TournamentStandings.Calculate(players, all, t.StartedRules!, [second.Bye]);
        Assert.Equal(1m, standings.Single(s => s.PlayerId == retired).Points);
        t.Finish(players, all, [second.Bye], t.LifecycleVersion, t.MatchesVersion, t.ResultsVersion, owner, now);
        Assert.Equal(TournamentStatus.Finished, t.Status);
    }

    [Fact]
    public void OnlyActivePlayersQualifyAndCutLocksWithdrawals()
    {
        var (t, p, games) = PlayoffTests.Ready();
        void Change(bool undo, string? reason = null) => t.ChangeWithdrawal(p[1], 1, undo, reason,
            t.MatchesVersion, p, games, [], t.OrganizerPlayerId, DateTimeOffset.UtcNow);
        Change(false);
        Assert.Throws<TournamentRuleViolationException>(() => Change(true));
        Change(true, "Error");
        Assert.Null(t.WithdrawalRound(p[1]));
        Change(false);
        PlayoffTests.Generate(t, p, games);
        Assert.DoesNotContain(p[1], t.CurrentPlayoff!.SeedOrder);
        Assert.Contains(p[8], t.CurrentPlayoff.SeedOrder.Take(8));
        Assert.Throws<TournamentConflictException>(() => Change(true, "Error"));
        Assert.Equal(3, t.Withdrawals.Count);
    }

    [Fact]
    public void FewerThanEightActiveBlocksTop()
    {
        var (t, p, games) = PlayoffTests.Ready(8);
        t.ChangeWithdrawal(p[1], 1, false, null, t.MatchesVersion, p, games, [], t.OrganizerPlayerId, DateTimeOffset.UtcNow);
        Assert.Throws<TournamentRuleViolationException>(() => PlayoffTests.Generate(t, p, games));
    }

    [PostgresFact]
    public async Task ConcurrentWithdrawalsRequireReloadBeforeSavingAnotherEvent()
    {
        using var factory = AccountTestFactory.Create();
        using var owner = factory.CreateClient();
        using var player = factory.CreateClient();
        var (id, players) = await PostgresByeTests.Seed(factory, owner, player, false);
        await IdentityTestSupport.SetCsrfAsync(owner);
        var path = $"/api/tournaments/{id}/rounds";
        (await owner.PostAsJsonAsync(path, new GenerateSwissRound(1))).EnsureSuccessStatusCode();
        using var left = factory.Services.CreateInitialClientScope();
        using var right = factory.Services.CreateInitialClientScope();
        var first = left.ServiceProvider.GetRequiredService<ITournamentDrafts>();
        var other = right.ServiceProvider.GetRequiredService<ITournamentDrafts>();
        var a = (await first.FindOwnedAsync(id, players[0], default))!;
        var b = (await other.FindOwnedAsync(id, players[0], default))!;
        var games = await left.ServiceProvider.GetRequiredService<ITournamentMatches>().ListAsync(id, default);
        var byes = await left.ServiceProvider.GetRequiredService<ITournamentByes>().ListAsync(id, default);
        a.ChangeWithdrawal(players[1], 1, false, null, a.MatchesVersion, players, games, byes, players[0], DateTimeOffset.UtcNow);
        b.ChangeWithdrawal(players[2], 1, false, null, b.MatchesVersion, players, games, byes, players[0], DateTimeOffset.UtcNow);
        await first.SaveAsync(a, default);
        await Assert.ThrowsAsync<TournamentConflictException>(() => other.SaveAsync(b, default));
        var state = (await owner.GetFromJsonAsync<SwissRoundsDto>(path))!;
        Assert.Equal(players[1], Assert.Single(state.Withdrawals!).PlayerId);
        Assert.Equal(1, state.WithdrawalRounds![players[1]]);
    }

    [PostgresFact]
    public async Task TwoPlayersWithdrawingTogetherStopsAdvanceAndAllowsExplicitFinish()
    {
        using var factory = AccountTestFactory.Create();
        using var owner = factory.CreateClient();
        using var player = factory.CreateClient();
        var (id, _) = await PostgresByeTests.Seed(factory, owner, player, false, 3);
        var path = $"/api/tournaments/{id}";
        await IdentityTestSupport.SetCsrfAsync(owner);
        var first = await owner.PostAsJsonAsync(path + "/rounds", new GenerateSwissRound(1));
        var pair = (await first.Content.ReadFromJsonAsync<SwissRoundDto>())!.Matches.Single();
        var rounds = (await owner.GetFromJsonAsync<SwissRoundsDto>(path + "/rounds"))!;
        var result = new RecordMatchResult("PlayerTwoWin", "Forfeit", null, 0,
            [pair.PlayerOneId, pair.PlayerTwoId], rounds.MatchesVersion);
        var response = await owner.PostAsJsonAsync($"{path}/matches/{pair.MatchId}/result", result);
        response.EnsureSuccessStatusCode();
        Assert.Equal("Finish", (await response.Content.ReadFromJsonAsync<MatchDto>())!.NextAction);
        var state = (await owner.GetFromJsonAsync<SwissRoundsDto>(path + "/rounds"))!;
        Assert.Equal(1, state.ActiveCount);
        Assert.Single(state.Rounds);
        Assert.Equal(2, state.Withdrawals!.Count);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(path + "/rounds", new GenerateSwissRound(2))).StatusCode);
        (await owner.PostAsJsonAsync(path + "/finish",
            new FinishTournament(state.LifecycleVersion, state.MatchesVersion, state.ResultsVersion))).EnsureSuccessStatusCode();
        var undo = new ChangeWithdrawal(pair.PlayerOneId, 1, true, "Error", state.MatchesVersion);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(path + "/rounds/withdrawals", undo)).StatusCode);
    }

    [PostgresFact]
    public async Task WithdrawalIsAuditedAndLastResultAdvancesWithActivePlayersOnly()
    {
        using var factory = AccountTestFactory.Create();
        using var owner = factory.CreateClient();
        using var player = factory.CreateClient();
        var (id, _) = await PostgresByeTests.Seed(factory, owner, player, false, 2);
        var path = $"/api/tournaments/{id}";
        var rounds = path + "/rounds";
        await IdentityTestSupport.SetCsrfAsync(owner);
        var first = await owner.PostAsJsonAsync(rounds, new GenerateSwissRound(1));
        var round = (await first.Content.ReadFromJsonAsync<SwissRoundDto>())!;
        var pair = round.Matches.Single();
        var initial = (await owner.GetFromJsonAsync<SwissRoundsDto>(rounds))!;
        var change = new ChangeWithdrawal(round.ByePlayerId!.Value, 1, false, null, initial.MatchesVersion);
        var url = rounds + "/withdrawals";
        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(url, change)).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(owner);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.PostAsJsonAsync(url, change)).StatusCode);
        (await owner.PostAsJsonAsync(url, change)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(url, change)).StatusCode);
        var state = (await owner.GetFromJsonAsync<SwissRoundsDto>(rounds))!;
        Assert.Equal(2, state.ActiveCount);
        Assert.Equal(round.ByePlayerId, state.Rounds.Single().ByePlayerId);
        (await owner.PostAsJsonAsync(url, change with { Undo = true, Reason = "Error", ExpectedMatchesVersion = state.MatchesVersion })).EnsureSuccessStatusCode();
        var match = path + "/matches/" + pair.MatchId;
        var version = (await owner.GetFromJsonAsync<MatchDto>(match))!.MatchesVersion;
        var result = new RecordMatchResult("Draw", "Played", null, 0, [pair.PlayerOneId], version);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(match + "/result", result with { ExpectedMatchesVersion = 0 })).StatusCode);
        Assert.Null((await owner.GetFromJsonAsync<MatchDto>(match))!.Result);
        var saved = await owner.PostAsJsonAsync(match + "/result", result);
        saved.EnsureSuccessStatusCode();
        Assert.Equal(2, (await saved.Content.ReadFromJsonAsync<MatchDto>())!.GeneratedRound);
        var after = (await owner.GetFromJsonAsync<SwissRoundsDto>(rounds))!;
        Assert.Equal(3, after.Withdrawals!.Count);
        Assert.DoesNotContain(pair.PlayerOneId, after.Rounds.Single(r => r.Number == 2).ParticipantOrder);
        var table = await owner.GetFromJsonAsync<StandingDto[]>(path + "/standings");
        Assert.Equal(1, table!.Single(r => r.PlayerId == pair.PlayerOneId).WithdrawalRound);
    }
}
