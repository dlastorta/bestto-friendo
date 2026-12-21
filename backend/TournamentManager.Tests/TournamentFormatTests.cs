using System.Net;
using System.Net.Http.Json;
using TournamentManager.Application.Features.Tournaments;
using TournamentManager.Domain.Tournaments;
using Xunit;

namespace TournamentManager.Tests;

public sealed class TournamentFormatTests
{
    [Theory]
    [InlineData(2, 3, false)]
    [InlineData(8, 3, false)]
    [InlineData(9, 4, false)]
    [InlineData(16, 4, false)]
    [InlineData(17, 5, true)]
    [InlineData(32, 5, true)]
    [InlineData(33, 6, true)]
    public void SuggestionsRespectThresholds(int size, int rounds, bool top) =>
        Assert.Equal((rounds, top), Tournament.SuggestFormat(size));

    [Fact]
    public void PlanIsVersionedAndFrozenAtStart()
    {
        var t = Tournament.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), "Copa");
        t.ConfigureRules(3, 1, 0, true, 3, ["Buchholz"], 0);
        t.ConfigureFormat(17, 4, true, 1);
        Assert.Throws<TournamentConflictException>(() => t.ConfigureFormat(8, 3, false, 1));
        Assert.Contains("Top 8", t.StartBlocker(7, 7));
        Assert.Throws<TournamentRuleViolationException>(() => t.Start(7, 7, 2, 0, DateTimeOffset.UtcNow));
        t.ConfigureFormat(8, 3, false, 2);
        t.Start(7, 7, 3, 0, DateTimeOffset.UtcNow);
        Assert.Throws<TournamentConflictException>(() => t.ConfigureFormat(10, 4, false, 3));
        Assert.Equal(3, t.SwissRounds);
    }

    [PostgresFact]
    public async Task HttpPlanRequiresOwnerAndPreservesResultWhenNoPairingExists()
    {
        using var factory = AccountTestFactory.Create();
        using var owner = factory.CreateClient();
        using var player = factory.CreateClient();
        var seed = await PostgresTournamentStartTests.Seed(factory, owner, player);
        var path = $"/api/tournaments/{seed.TournamentId}";
        var before = (await owner.GetFromJsonAsync<TournamentDto>(path))!;
        var suggestion = (await owner.GetFromJsonAsync<TournamentFormat>("/api/tournaments/format-suggestion?players=17"))!;
        Assert.Equal(new TournamentFormat(17, 5, true), suggestion);
        var update = new UpdateFormat(new(2, 2, false), before.RulesVersion);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.PutAsJsonAsync(path + "/format", update)).StatusCode);
        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(path + "/format", update)).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(owner);
        var response = await owner.PutAsJsonAsync(path + "/format", update);
        response.EnsureSuccessStatusCode();
        var updated = (await response.Content.ReadFromJsonAsync<TournamentDto>())!;
        Assert.Equal(update.Format, updated.Format);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PutAsJsonAsync(path + "/format", update)).StatusCode);
        (await owner.PostAsJsonAsync(path + "/start", new StartTournament(updated.RulesVersion, updated.ParticipationVersion))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PutAsJsonAsync(path + "/format", update with { ExpectedRulesVersion = updated.RulesVersion })).StatusCode);
        var first = await owner.PostAsJsonAsync(path + "/rounds", new GenerateSwissRound(1));
        var match = (await first.Content.ReadFromJsonAsync<SwissRoundDto>())!.Matches.Single().MatchId;
        var url = $"{path}/matches/{match}";
        var result = await owner.PostAsJsonAsync(url + "/result", new RecordMatchResult("Draw", "Played", null, 0));
        Assert.NotNull((await result.Content.ReadFromJsonAsync<MatchDto>())!.AdvanceError);
        Assert.Equal("Draw", (await owner.GetFromJsonAsync<MatchDto>(url))!.Result!.Outcome);
        Assert.Single((await owner.GetFromJsonAsync<SwissRoundsDto>(path + "/rounds"))!.Rounds);
    }

    [PostgresFact]
    public async Task AutomaticAdvanceIncludesByeAndStopsAtLimit()
    {
        using var factory = AccountTestFactory.Create();
        using var owner = factory.CreateClient();
        using var player = factory.CreateClient();
        var (id, _) = await PostgresByeTests.Seed(factory, owner, player, false, 2);
        var path = $"/api/tournaments/{id}";
        await IdentityTestSupport.SetCsrfAsync(owner);
        var first = await owner.PostAsJsonAsync(path + "/rounds", new GenerateSwissRound(1));
        first.EnsureSuccessStatusCode();
        var game = (await first.Content.ReadFromJsonAsync<SwissRoundDto>())!.Matches.Single().MatchId;
        var result = new RecordMatchResult("Draw", "Played", null, 0);
        var url = $"{path}/matches/{game}/result";
        var saved = await owner.PostAsJsonAsync(url, result);
        Assert.Equal(2, (await saved.Content.ReadFromJsonAsync<MatchDto>())!.GeneratedRound);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(url, result)).StatusCode);
        var correction = await owner.PostAsJsonAsync(url, new RecordMatchResult("PlayerOneWin", "Played", "Corrección", 1));
        Assert.Null((await correction.Content.ReadFromJsonAsync<MatchDto>())!.GeneratedRound);
        var rounds = (await owner.GetFromJsonAsync<SwissRoundsDto>(path + "/rounds"))!.Rounds;
        Assert.Equal(2, rounds.Count);
        Assert.NotEqual(rounds[0].ByePlayerId, rounds[1].ByePlayerId);
        var last = await owner.PostAsJsonAsync($"{path}/matches/{rounds[1].Matches.Single().MatchId}/result", result);
        Assert.Equal("Finish", (await last.Content.ReadFromJsonAsync<MatchDto>())!.NextAction);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(path + "/rounds", new GenerateSwissRound(3))).StatusCode);
    }
}
