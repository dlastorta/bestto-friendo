using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Decks;
using TournamentManager.Application.Features.Games;
using TournamentManager.Application.Features.Tournaments;
using TournamentManager.Domain.Games;
using TournamentManager.Domain.Tournaments;
using TournamentManager.Infrastructure.Persistence;
using Xunit;

namespace TournamentManager.Tests;

public sealed class PostgresMetagameTests
{
    [Fact]
    public async Task TaxonomyAndReportsRespectRolesSnapshotsPublicationAndRevocation()
    {
        if (Environment.GetEnvironmentVariable("RUN_POSTGRES_INTEGRATION") != "true") return;
        using var factory = new WebApplicationFactory<Program>();
        using var owner = factory.CreateClient(); using var player = factory.CreateClient(); using var anonymous = factory.CreateClient();
        var seed = await PostgresTournamentStartTests.Seed(factory, owner, player);
        var dto = (await owner.GetFromJsonAsync<TournamentDto>($"/api/tournaments/{seed.TournamentId}"))!;
        var taxonomy = $"/api/games/{dto.GameId}/taxonomy";
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(taxonomy + "/formats", new CreateFormat("Estándar"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.PostAsJsonAsync(taxonomy + "/formats", new CreateFormat("Estándar"))).StatusCode);
        Guid account;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TournamentDbContext>();
            account = db.Players.Single(p => p.Id == seed.OwnerId).AccountId;
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            var user = (await users.FindByIdAsync(account.ToString()))!;
            Assert.True((await users.AddToRoleAsync(user, "CatalogAdmin")).Succeeded);
        }
        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(taxonomy + "/formats", new CreateFormat("Estándar"))).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(owner);
        var created = await owner.PostAsJsonAsync(taxonomy + "/formats", new CreateFormat("Estándar")); created.EnsureSuccessStatusCode();
        var format = (await created.Content.ReadFromJsonAsync<FormatResponse>())!;
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(taxonomy + "/formats", new CreateFormat(" estándar "))).StatusCode);
        var archetypeResponse = await owner.PostAsJsonAsync(taxonomy + "/archetypes", new CreateArchetype("Control", format.Id)); archetypeResponse.EnsureSuccessStatusCode();
        var archetype = (await archetypeResponse.Content.ReadFromJsonAsync<FormatResponse>())!;
        var deck = (await player.GetFromJsonAsync<DeckDto>($"/api/decks/{seed.DeckId}"))!;
        (await player.PutAsJsonAsync($"/api/decks/{seed.DeckId}", new EditDeck(deck.Current.Name, deck.Current.ListText, deck.Current.FactionIds.ToArray(), deck.Version, format.Id, archetype.Id))).EnsureSuccessStatusCode();
        (await player.PostAsJsonAsync($"/api/registrations/{seed.TournamentId}/deck/replace", new ReplacePresentedDeck(seed.DeckId, 2, 1, "Clasificación declarada"))).EnsureSuccessStatusCode();
        using (var scope = factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider; var drafts = sp.GetRequiredService<ITournamentDrafts>();
            var t = (await drafts.FindOwnedAsync(seed.TournamentId, seed.OwnerId, default))!;
            t.Start(2, 2, t.RulesVersion, t.ParticipationVersion, DateTimeOffset.UtcNow);
            await drafts.SaveAsync(t, default);
            Guid[] players = [seed.OwnerId, seed.PlayerId];
            var round = SwissRound.Generate(t, 1, players, [], [], players, seed.OwnerId, DateTimeOffset.UtcNow);
            await sp.GetRequiredService<ISwissRounds>().AddAsync(round, default);
            round.Matches[0].RecordResult(t, "Draw", "Played", null, 0, seed.OwnerId, DateTimeOffset.UtcNow);
            await sp.GetRequiredService<ITournamentMatches>().SaveAsync(default);
            t.Finish(players, round.Matches, [], t.LifecycleVersion, t.MatchesVersion, t.ResultsVersion, seed.OwnerId, DateTimeOffset.UtcNow);
            await drafts.SaveAsync(t, default);
        }
        var url = $"/api/public/metagame?gameId={dto.GameId}";
        Assert.Empty((await anonymous.GetFromJsonAsync<MetagameReport>(url))!.Tournaments);
        (await owner.PostAsJsonAsync($"/api/tournaments/{seed.TournamentId}/publication", new SetTournamentPublication(true, 0, 1))).EnsureSuccessStatusCode();
        var report = Assert.Single((await anonymous.GetFromJsonAsync<MetagameReport>(url))!.Tournaments);
        Assert.Equal(2, report.ExcludedRegistrations); Assert.Empty(report.Formats);
        (await player.PostAsJsonAsync($"/api/registrations/{seed.TournamentId}/deck/visibility", new SetDeckVisibility(true, 2, 1))).EnsureSuccessStatusCode();
        // Library changes after presentation cannot change statistical categories.
        (await player.PutAsJsonAsync($"/api/decks/{seed.DeckId}", new EditDeck("Sin categoría", "otra lista", deck.Current.FactionIds.ToArray(), 2))).EnsureSuccessStatusCode();
        report = Assert.Single((await anonymous.GetFromJsonAsync<MetagameReport>(url + $"&formatId={format.Id}&tournamentId={seed.TournamentId}"))!.Tournaments);
        var row = Assert.Single(Assert.Single(report.Formats).Archetypes);
        Assert.Equal("Control", row.Name); Assert.Equal(1, row.Draws); Assert.Equal(1, row.Points); Assert.Equal(1, report.ExcludedRegistrations);
        var raw = await anonymous.GetStringAsync(url);
        Assert.DoesNotContain("Lista original", raw); Assert.DoesNotContain("sourceDeck", raw); Assert.DoesNotContain("playerId", raw);
        Assert.True((await anonymous.GetAsync(url)).Headers.CacheControl!.NoStore);
        Assert.Empty((await anonymous.GetFromJsonAsync<MetagameReport>($"/api/public/metagame?gameId={Guid.NewGuid()}"))!.Tournaments);
        (await player.PostAsJsonAsync($"/api/registrations/{seed.TournamentId}/deck/visibility", new SetDeckVisibility(false, 2, 2))).EnsureSuccessStatusCode();
        Assert.Empty(Assert.Single((await anonymous.GetFromJsonAsync<MetagameReport>(url))!.Tournaments).Formats);
        (await owner.PostAsJsonAsync($"/api/tournaments/{seed.TournamentId}/reopen", new ReopenTournament(1, "Corregir"))).EnsureSuccessStatusCode();
        Assert.Empty((await anonymous.GetFromJsonAsync<MetagameReport>(url))!.Tournaments);
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            await users.RemoveFromRoleAsync((await users.FindByIdAsync(account.ToString()))!, "CatalogAdmin");
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync(taxonomy + "/formats", new CreateFormat("Otro"))).StatusCode);
    }
    private sealed record FormatResponse(Guid Id);
}
