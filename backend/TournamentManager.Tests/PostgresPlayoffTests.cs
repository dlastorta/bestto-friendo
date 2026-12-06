using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Decks;
using TournamentManager.Application.Features.Games;
using TournamentManager.Application.Features.Identity;
using TournamentManager.Application.Features.Tournaments;
using TournamentManager.Domain.Decks;
using TournamentManager.Domain.Tournaments;
using Xunit;

namespace TournamentManager.Tests;

public sealed class PostgresPlayoffTests
{
    private static async Task<(Guid Id, Guid[] Players)> Seed(WebApplicationFactory<Program> factory, HttpClient owner, HttpClient player)
    {
        var seed = await PostgresTournamentStartTests.Seed(factory, owner, player);
        var players = new List<Guid> { seed.OwnerId, seed.PlayerId };
        using var scope = factory.Services.CreateScope(); var s = scope.ServiceProvider;
        var store = s.GetRequiredService<ITournamentDrafts>();
        var t = (await store.FindOwnedAsync(seed.TournamentId, seed.OwnerId, default))!;
        var game = (await s.GetRequiredService<IGameCatalog>().FindAsync(t.GameId, default))!;
        for (var i = 0; i < 6; i++)
        {
            using var client = factory.CreateClient();
            await IdentityEndpointsTests.RegisterAndLogin(client, $"top-{Guid.NewGuid():N}@example.test", $"Top jugador {i}", factory);
            var id = (await client.GetFromJsonAsync<PlayerProfile>("/api/me"))!.Id; players.Add(id);
            var deck = Deck.Create(id, game, "Mazo privado", "LISTA SECRETA TOP", game.Factions.Select(f => f.Id));
            await s.GetRequiredService<IDeckLibrary>().AddAsync(deck, default);
            var reg = TournamentRegistration.Create(t, id, DateTimeOffset.UtcNow);
            reg.Present(t, deck, 1, DateTimeOffset.UtcNow);
            await s.GetRequiredService<ITournamentRegistrations>().AddAsync(reg, default);
        }
        t.Start(8, 8, t.RulesVersion, t.ParticipationVersion, DateTimeOffset.UtcNow);
        await store.SaveAsync(t, default);
        var round = SwissRound.Generate(t, 1, players, [], [], players, seed.OwnerId, DateTimeOffset.UtcNow);
        await s.GetRequiredService<ISwissRounds>().AddAsync(round, default);
        foreach (var m in round.Matches) m.RecordResult(t, "Draw", "Played", null, 0, seed.OwnerId, DateTimeOffset.UtcNow);
        await s.GetRequiredService<ITournamentMatches>().SaveAsync(default);
        return (t.Id, players.ToArray());
    }
    private static PlayoffCommand Command(TournamentDto t) => new(t.LifecycleVersion, t.MatchesVersion, t.ResultsVersion);

    [Fact]
    public async Task HttpTopPersistsHistoryPermissionsClosureAndPrivatePublication()
    {
        if (Environment.GetEnvironmentVariable("RUN_POSTGRES_INTEGRATION") != "true") return;
        using var factory = AccountTestFactory.Create(seedEmailBudget: 20);
        using var owner = factory.CreateClient(); using var player = factory.CreateClient(); using var anon = factory.CreateClient();
        var (id, players) = await Seed(factory, owner, player); var path = $"/api/tournaments/{id}";
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync(path + "/playoffs")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync(path + "/playoffs")).StatusCode);
        using (var otherScope = factory.Services.CreateScope())
        {
            var otherUsers = otherScope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            var profile = await otherScope.ServiceProvider.GetRequiredService<TournamentManager.Infrastructure.Persistence.TournamentDbContext>().Players.FindAsync(players[1]);
            var otherAccount = await otherUsers.FindByIdAsync(profile!.AccountId.ToString());
            Assert.True((await otherUsers.AddToRoleAsync(otherAccount!, "TournamentOrganizer")).Succeeded);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(path + "/playoffs")).StatusCode);
        var state = (await owner.GetFromJsonAsync<TournamentDto>(path))!;
        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(path + "/playoffs/generate", Command(state))).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(owner);
        async Task<PlayoffView> Execute(string action, PlayoffCommand command)
        {
            var response = await owner.PostAsJsonAsync(path + "/playoffs/" + action, command);
            response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<PlayoffView>())!;
        }
        var view = await Execute("generate", Command(state));
        Assert.Equal(4, view.Brackets[0].Matches.Count);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(path + "/playoffs/generate", Command(state))).StatusCode);
        view = await Execute("generate", Command(view.Tournament) with { Reason = "Revisión auditada" });
        Assert.Equal(2, view.Brackets.Count);
        view = await Execute("start", Command(view.Tournament));
        for (var stage = 1; stage <= 3; stage++)
        {
            foreach (var match in view.Brackets[0].Matches.Where(m => m.Stage == stage).ToArray())
                view = await Execute($"matches/{match.Id}/result", Command(view.Tournament) with { Outcome = "PlayerOneWin", Kind = "Played", ExpectedVersion = 0 });
            if (stage < 3) view = await Execute("advance", Command(view.Tournament));
        }
        var persisted = (await owner.GetFromJsonAsync<PlayoffView>(path + "/playoffs"))!;
        Assert.Equal(7, persisted.Brackets[0].Matches.Count); Assert.NotNull(persisted.Brackets[0].ChampionId);
        (await owner.PostAsJsonAsync(path + "/finish", new FinishTournament(view.Tournament.LifecycleVersion,
            view.Tournament.MatchesVersion, view.Tournament.ResultsVersion))).EnsureSuccessStatusCode();
        state = (await owner.GetFromJsonAsync<TournamentDto>(path))!;
        (await owner.PostAsJsonAsync(path + "/publication", new SetTournamentPublication(true, state.PublicationVersion, state.LifecycleVersion))).EnsureSuccessStatusCode();
        var publicResponse = await anon.GetAsync($"/api/public/tournaments/{id}"); publicResponse.EnsureSuccessStatusCode();
        var json = await publicResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("LISTA SECRETA", json); Assert.DoesNotContain("actorPlayerId", json); Assert.DoesNotContain("Revisión auditada", json);
        var published = (await publicResponse.Content.ReadFromJsonAsync<PublicTournament>())!;
        Assert.Equal(persisted.Brackets[0].ChampionId, published.Playoff!.ChampionId);
        Assert.All(published.Standings, s => Assert.Equal(1, s.Points));
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        // Revalidation applies to an already authenticated owner cookie.
        var account = await users.FindByIdAsync((await scope.ServiceProvider.GetRequiredService<TournamentManager.Infrastructure.Persistence.TournamentDbContext>()
            .Players.FindAsync(players[0]))!.AccountId.ToString());
        Assert.True((await users.RemoveFromRoleAsync(account!, "TournamentOrganizer")).Succeeded);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(path + "/playoffs")).StatusCode);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public async Task StartingTopAndCorrectingSwissSerializeInEitherCommitOrder(bool topFirst)
    {
        if (Environment.GetEnvironmentVariable("RUN_POSTGRES_INTEGRATION") != "true") return;
        using var factory = AccountTestFactory.Create(seedEmailBudget: 20); using var owner = factory.CreateClient(); using var player = factory.CreateClient();
        var (id, p) = await Seed(factory, owner, player);
        using (var setup = factory.Services.CreateScope())
        {
            var s = setup.ServiceProvider; var store = s.GetRequiredService<ITournamentDrafts>();
            var t = (await store.FindOwnedAsync(id, p[0], default))!;
            PlayoffTests.Generate(t, p, (await s.GetRequiredService<ITournamentMatches>().ListAsync(id, default)).ToArray());
            await store.SaveAsync(t, default);
        }
        using var a = factory.Services.CreateScope(); using var b = factory.Services.CreateScope();
        var sa = a.ServiceProvider.GetRequiredService<ITournamentDrafts>(); var sb = b.ServiceProvider.GetRequiredService<ITournamentDrafts>();
        var ta = (await sa.FindOwnedAsync(id, p[0], default))!; var tb = (await sb.FindOwnedAsync(id, p[0], default))!;
        PlayoffTests.Start(ta);
        var mb = b.ServiceProvider.GetRequiredService<ITournamentMatches>();
        var game = (await mb.ListAsync(id, default))[0];
        game.RecordResult(tb, "PlayerOneWin", "Played", "Corrección concurrente", game.Version, p[0], DateTimeOffset.UtcNow);
        if (topFirst) { await sa.SaveAsync(ta, default); await Assert.ThrowsAsync<TournamentConflictException>(() => mb.SaveAsync(default)); }
        else { await mb.SaveAsync(default); await Assert.ThrowsAsync<TournamentConflictException>(() => sa.SaveAsync(ta, default)); }
        using var check = factory.Services.CreateScope();
        var saved = (await check.ServiceProvider.GetRequiredService<ITournamentDrafts>().FindOwnedAsync(id, p[0], default))!;
        Assert.Equal(topFirst, saved.CurrentPlayoff!.StartedAt is not null);
        var loaded = (await check.ServiceProvider.GetRequiredService<ITournamentMatches>().ListAsync(id, default)).Single(m => m.Id == game.Id);
        Assert.Equal(topFirst ? 1 : 2, loaded.Version);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public async Task AdvancingAndChangingWinnerSerializeWithoutPartialStage(bool advanceFirst)
    {
        if (Environment.GetEnvironmentVariable("RUN_POSTGRES_INTEGRATION") != "true") return;
        using var factory = AccountTestFactory.Create(seedEmailBudget: 20);
        using var owner = factory.CreateClient(); using var player = factory.CreateClient();
        var (id, players) = await Seed(factory, owner, player);
        using (var setup = factory.Services.CreateScope())
        {
            var store = setup.ServiceProvider.GetRequiredService<ITournamentDrafts>();
            var t = (await store.FindOwnedAsync(id, players[0], default))!;
            var matches = await setup.ServiceProvider.GetRequiredService<ITournamentMatches>().ListAsync(id, default);
            PlayoffTests.Generate(t, players, matches.ToArray());
            PlayoffTests.Start(t);
            foreach (var match in t.CurrentPlayoff!.Matches) PlayoffTests.Result(t, match);
            await store.SaveAsync(t, default);
        }
        using var a = factory.Services.CreateScope(); using var b = factory.Services.CreateScope();
        var sa = a.ServiceProvider.GetRequiredService<ITournamentDrafts>();
        var sb = b.ServiceProvider.GetRequiredService<ITournamentDrafts>();
        var ta = (await sa.FindOwnedAsync(id, players[0], default))!;
        var tb = (await sb.FindOwnedAsync(id, players[0], default))!;
        var corrected = tb.CurrentPlayoff!.Matches.OrderBy(m => m.Slot).First();
        PlayoffTests.Advance(ta);
        PlayoffTests.Result(tb, corrected, "PlayerTwoWin", "Ganador corregido concurrentemente");
        if (advanceFirst)
        {
            await sa.SaveAsync(ta, default);
            await Assert.ThrowsAsync<TournamentConflictException>(() => sb.SaveAsync(tb, default));
        }
        else
        {
            await sb.SaveAsync(tb, default);
            await Assert.ThrowsAsync<TournamentConflictException>(() => sa.SaveAsync(ta, default));
        }
        using var check = factory.Services.CreateScope();
        var saved = (await check.ServiceProvider.GetRequiredService<ITournamentDrafts>().FindOwnedAsync(id, players[0], default))!.CurrentPlayoff!;
        Assert.Equal(advanceFirst ? 6 : 4, saved.Matches.Count);
        var result = saved.Matches.Single(m => m.Id == corrected.Id);
        Assert.Equal(advanceFirst ? 1 : 2, result.Results.Count);
        Assert.Equal(advanceFirst ? corrected.PlayerOneId : corrected.PlayerTwoId, result.WinnerId);
    }
}
