using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Clients;
using TournamentManager.Application.Features.Decks;
using TournamentManager.Application.Features.Games;
using TournamentManager.Application.Features.Identity;
using TournamentManager.Application.Features.Tournaments;
using TournamentManager.Domain.Decks;
using TournamentManager.Domain.Games;
using TournamentManager.Domain.Tournaments;
using TournamentManager.Infrastructure.Persistence;
using Xunit;

namespace TournamentManager.Tests;

public sealed class PostgresClientsTests
{
    [PostgresFact]
    public async Task SeparateDatabasesIsolateAccountsCookiesCatalogDecksAndInvitations()
    {
        var connection = Environment.GetEnvironmentVariable("CLIENT_ISOLATION_CONNECTION");
        Assert.False(string.IsNullOrWhiteSpace(connection), "Preparar una segunda base vacía mediante CLIENT_ISOLATION_CONNECTION.");
        var mailbox = new TestMailbox();
        using var factory = AccountTestFactory.Create(mailbox);
        var config = factory.Services.GetRequiredService<IConfiguration>();
        var connectionKey = $"Client_{Guid.NewGuid():N}";
        config[$"ConnectionStrings:{connectionKey}"] = connection;
        await using (var db = new TournamentDbContext(new DbContextOptionsBuilder<TournamentDbContext>().UseNpgsql(connection).Options))
        {
            await db.Database.MigrateAsync();
            Assert.False(await db.Users.AnyAsync(), "Usar una base nueva por ejecución; no reutilizar datos de otro cliente.");
        }
        using var root = factory.CreateClient();
        var email = $"tenant-{Guid.NewGuid():N}@example.test";
        await IdentityEndpointsTests.RegisterAndLogin(root, email, "Cuenta inicial", factory);
        var rootProfile = (await root.GetFromJsonAsync<PlayerProfile>("/api/me"))!;
        Guid gameId, deckId, invite, tournamentId, expenseId, receiptId;
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            var user = (await users.FindByEmailAsync(email))!;
            config["Platform:AdministratorAccountIds:0"] = user.Id.ToString();
            var game = Game.Create($"Privado-{Guid.NewGuid():N}", ["Azul"], 1, 1);
            await scope.ServiceProvider.GetRequiredService<IGameCatalog>().AddAsync(game, default);
            gameId = game.Id;
            var deck = Deck.Create(rootProfile.Id, game, "Mazo privado", "1 x Carta secreta", game.Factions.Select(f => f.Id));
            await scope.ServiceProvider.GetRequiredService<IDeckLibrary>().AddAsync(deck, default);
            deckId = deck.Id;
            var tournament = Tournament.CreateDraft(rootProfile.Id, game.Id, "Solo cliente inicial");
            tournament.EnableRegistrationLink();
            await scope.ServiceProvider.GetRequiredService<ITournamentDrafts>().AddAsync(tournament, default);
            tournamentId = tournament.Id;
            var ledger = TournamentManager.Domain.Finance.TournamentLedger.Create(tournament.Id, "ARS", 100);
            ledger.SaveBudget([new("Local privado", 300)], 3, 10, "", ledger.Version, rootProfile.Id, DateTimeOffset.UtcNow);
            await scope.ServiceProvider.GetRequiredService<TournamentManager.Application.Features.Finance.ITournamentFinance>().SaveAsync(ledger, true, default);
            var expense = ledger.Add("Expense", null, 20, "Privado", "Gasto del cliente", ledger.Version, rootProfile.Id, DateTimeOffset.UtcNow);
            expenseId = expense.Id;
            var bytes = "%PDF-1.7\nprivate receipt"u8.ToArray();
            var receipt = ledger.AttachReceipt(expenseId, "privado.pdf", "application/pdf", bytes.Length,
                TournamentManager.Application.Features.Finance.ReceiptUpload.Validate("privado.pdf", "application/pdf", bytes),
                "", ledger.Version, rootProfile.Id, DateTimeOffset.UtcNow);
            receiptId = receipt.Id;
            await scope.ServiceProvider.GetRequiredService<TournamentManager.Application.Features.Finance.ITournamentFinance>()
                .SaveReceiptAsync(ledger, receipt, bytes, default);
            invite = tournament.RegistrationToken!.Value;
            var social = TournamentManager.Domain.ThirdTime.ThirdTimeEvent.Create(tournamentId);
            social.Record(null, "Evento privado", "Lugar privado", null, null, false, null, 0, rootProfile.Id, DateTimeOffset.UtcNow);
            social.Record(Guid.NewGuid(), "Invitado privado", null, null, "Yes", true, null, 1, rootProfile.Id, DateTimeOffset.UtcNow);
            await scope.ServiceProvider.GetRequiredService<TournamentManager.Application.Features.ThirdTime.IThirdTimeStore>()
                .SaveAsync(social, true, default);
        }
        var host = $"client-{Guid.NewGuid():N}.example.test";
        var create = new CreateClient("Cliente aislado", $"https://{host}", connectionKey);
        root.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await root.PostAsJsonAsync("/api/platform/clients", create)).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(root);
        var created = await root.PostAsJsonAsync("/api/platform/clients", create);
        created.EnsureSuccessStatusCode();
        var tenant = (await created.Content.ReadFromJsonAsync<ClientView>())!;
        Assert.Equal(HttpStatusCode.BadRequest, (await root.PostAsJsonAsync("/api/platform/clients", create with { Origin = "https://other.example.test" })).StatusCode);
        using var browser = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(create.Origin!), AllowAutoRedirect = false });
        await IdentityTestSupport.SetCsrfAsync(browser);
        (await browser.PostAsJsonAsync("/api/auth/register", new RegisterAccount(email, "a long password", "Cuenta independiente"))).EnsureSuccessStatusCode();
        var body = mailbox.Messages.Last(m => m.Email == email).Body;
        var link = body.Split('\n').Single(line => line.StartsWith("http"));
        Assert.StartsWith(create.Origin!, link);
        var query = QueryHelpers.ParseQuery(link[(link.IndexOf('?') + 1)..]);
        var confirmation = new EmailToken(query["email"], query["token"]);
        Assert.Equal(HttpStatusCode.BadRequest, (await root.PostAsJsonAsync("/api/auth/confirm-email", confirmation)).StatusCode);
        (await browser.PostAsJsonAsync("/api/auth/confirm-email", confirmation)).EnsureSuccessStatusCode();
        var login = await browser.PostAsJsonAsync("/api/auth/login", new LoginAccount(email, "a long password"));
        login.EnsureSuccessStatusCode();
        await IdentityTestSupport.SetCsrfAsync(browser);
        var profile = (await browser.GetFromJsonAsync<PlayerProfile>("/api/me"))!;
        Assert.NotEqual(rootProfile.Id, profile.Id);
        Assert.Equal("Cuenta independiente", profile.DisplayName);
        using (var scope = factory.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<CurrentClient>().Select(new(tenant.Id, tenant.Name, tenant.Origin,
                connectionKey, new Npgsql.NpgsqlConnectionStringBuilder(connection).Database));
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            var user = (await users.FindByEmailAsync(email))!;
            Assert.True((await users.AddToRoleAsync(user, "CatalogAdmin")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, "TournamentOrganizer")).Succeeded);
            // Even an accidentally listed tenant account cannot operate the platform from that tenant.
            config["Platform:AdministratorAccountIds:1"] = user.Id.ToString();
        }
        Assert.True((await browser.GetFromJsonAsync<PlayerProfile>("/api/me"))!.CanManageCatalog);
        Assert.False((await root.GetFromJsonAsync<PlayerProfile>("/api/me"))!.CanManageCatalog);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync("/api/platform/clients")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/api/games/{gameId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/api/decks/{deckId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/api/tournaments/{tournamentId}/finance")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/api/tournaments/{tournamentId}/third-time")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.PutAsJsonAsync($"/api/tournaments/{tournamentId}/third-time",
            new TournamentManager.Application.Features.ThirdTime.SaveThirdTime("Intento ajeno", null, null, "Cambio", 2))).StatusCode);
        var receiptPath = $"/api/tournaments/{tournamentId}/finance/entries/{expenseId}/receipts";
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(receiptPath + $"/{receiptId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.SendAsync(PostgresFinanceTests.ReceiptRequest(receiptPath, 4, "Intento ajeno"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.PutAsJsonAsync($"/api/tournaments/{tournamentId}/finance/budget",
            new TournamentManager.Application.Features.Finance.SaveTournamentBudget([new("Intento ajeno", 1)], 1, 0, "Cambio", 2))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/api/registrations/invite/{invite}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.PostAsJsonAsync($"/api/registrations/invite/{invite}", new { })).StatusCode);
        // Supplying a tenant selector header cannot change the host-bound database.
        browser.DefaultRequestHeaders.Add("X-Client-Id", TournamentManager.Domain.Clients.Client.InitialId.ToString());
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/api/games/{gameId}")).StatusCode);
        Assert.Equal("Cuenta inicial", (await root.GetFromJsonAsync<PlayerProfile>("/api/me"))!.DisplayName);
        using var copiedCookie = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        copiedCookie.DefaultRequestHeaders.Add("Cookie", login.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("TournamentManager.Session=")).Split(';')[0]);
        Assert.Equal(HttpStatusCode.Unauthorized, (await copiedCookie.GetAsync("/api/me")).StatusCode);
        using var unknown = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://unregistered.example.test") });
        Assert.Equal(HttpStatusCode.NotFound, (await unknown.GetAsync("/api/games")).StatusCode);
    }
}
