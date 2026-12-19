using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Games;
using TournamentManager.Application.Features.Games.CreateGame;
using Xunit;

namespace TournamentManager.Tests;

/// <summary>
/// Prueba integrada real habilitada al configurar RUN_POSTGRES_INTEGRATION=true.
/// Requiere una base aislada con la migración aplicada.
/// </summary>
public sealed class PostgresGameCatalogIntegrationTests
{
    [PostgresFact]
    public async Task CreateAndGetGame_PersistToPostgres_WhenIntegrationDatabaseIsConfigured()
    {
        using var factory = AccountTestFactory.Create().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddAuthentication("CatalogTest")
                .AddScheme<AuthenticationSchemeOptions, CatalogAdminTestAuthentication>("CatalogTest", _ => { })));
        using var client = factory.CreateClient();
        await IdentityTestSupport.SetCsrfAsync(client);
        var name = $"Integration-{Guid.NewGuid():N}";
        var command = new CreateGameCommand(name, ["Casa A", "Casa B"], 1, 2);

        var createdResponse = await client.PostAsJsonAsync("/api/games", command);
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        var created = await createdResponse.Content.ReadFromJsonAsync<GameDto>();
        Assert.NotNull(created);

        var found = await client.GetFromJsonAsync<GameDto>($"/api/games/{created.Id}");
        Assert.NotNull(found);
        Assert.Equal(name, found.Name);
        Assert.Equal(2, found.Factions.Count);

        var path = $"/api/games/{created.Id}";
        var edit = new EditGame(found.Version, 1, 1, [
            new(found.Factions[0].Id, "Casa Alfa", false),
            new(found.Factions[1].Id, "Casa B", true),
            new(null, "Casa C", false)]);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path, edit)).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(client);
        (await client.PutAsJsonAsync(path, edit)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(path, edit)).StatusCode);
        var result = (await client.GetFromJsonAsync<GameDto>(path))!;
        Assert.Equal(1, result.MaximumFactions);
        Assert.Equal(3, result.Factions.Count);
        Assert.Contains(result.Factions, f => f.Id == found.Factions[0].Id && f.Name == "Casa Alfa");
        Assert.Contains(result.Factions, f => f.Id == found.Factions[1].Id && f.Disabled);
    }
}
