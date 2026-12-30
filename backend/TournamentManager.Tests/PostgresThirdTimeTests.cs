using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Clients;
using TournamentManager.Application.Features.ThirdTime;
using TournamentManager.Domain.Clients;
using TournamentManager.Domain.ThirdTime;
using TournamentManager.Infrastructure.Persistence;
using Xunit;

namespace TournamentManager.Tests;

[Collection("Initial client modules")]
public sealed class PostgresThirdTimeTests
{
    [PostgresFact]
    public async Task ManualGuestsRequireOwnerCsrfAndIndependentModuleAndKeepReadOnlyHistory()
    {
        using var factory = AccountTestFactory.Create();
        using var owner = factory.CreateClient(); using var other = factory.CreateClient();
        var seed = await PostgresTournamentStartTests.Seed(factory, owner, other);
        Guid accountId;
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TournamentDbContext>();
            accountId = (await db.Players.SingleAsync(p => p.Id == seed.OwnerId)).AccountId!.Value;
        }
        var path = $"/api/tournaments/{seed.TournamentId}/third-time";
        var platform = $"/api/platform/clients/{Client.InitialId}/third-time";
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PutAsJsonAsync(platform, new SetThirdTimeModule(true, 0))).StatusCode);
        factory.Services.GetRequiredService<IConfiguration>()["Platform:AdministratorAccountIds:0"] = accountId.ToString();
        var initial = (await owner.GetFromJsonAsync<ClientView[]>("/api/platform/clients"))!.Single(c => c.Id == Client.InitialId);
        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(platform, new SetThirdTimeModule(true, initial.Version))).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(owner);
        var enable = await owner.PutAsJsonAsync(platform, new SetThirdTimeModule(true, initial.Version));
        enable.EnsureSuccessStatusCode();
        var enabled = (await enable.Content.ReadFromJsonAsync<ClientView>())!;
        Assert.Equal(initial.FinanceEnabled, enabled.FinanceEnabled);
        var command = new SaveThirdTime("Cena privada", "Club", null, null, 0);
        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(path, command)).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(owner);
        (await owner.PutAsJsonAsync(path, command)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PutAsJsonAsync(path, command)).StatusCode);
        var guest = await owner.PostAsJsonAsync(path + "/guests", new SaveThirdTimeGuest("Invitado sin cuenta", "NoAnswer", false, null, 1));
        guest.EnsureSuccessStatusCode();
        var view = (await guest.Content.ReadFromJsonAsync<ThirdTimeView>())!;
        var guestId = Assert.Single(view.Guests).GuestId;
        var correction = new SaveThirdTimeGuest("Nombre corregido", "Yes", true, "Confirmó presencialmente", 2);
        (await owner.PutAsJsonAsync(path + $"/guests/{guestId}", correction)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync(path)).StatusCode);
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TournamentDbContext>();
            var userId = (await db.Players.SingleAsync(p => p.Id == seed.PlayerId)).AccountId!.Value;
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(userId.ToString()))!, "TournamentOrganizer")).Succeeded);
        }
        var purchase = new PurchaseRequest(guestId!.Value, "Pan", 10.01m, "ARS", [guestId.Value], 3);
        var purchases = path + "/purchases";
        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(purchases, purchase)).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(owner);
        (await owner.PostAsJsonAsync(purchases, purchase)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(purchases, purchase)).StatusCode);
        var accounts = (await owner.GetFromJsonAsync<ThirdTimeView>(path))!.Accounts!;
        Assert.Equal(10.01m, Assert.Single(accounts.Balances).Share);
        Assert.Equal(guestId, Assert.Single(accounts.Entries).Participants!.Single());
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync(purchases, purchase)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync(path, command)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync(path + $"/guests/{guestId}", correction)).StatusCode);
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var lease = await scope.ServiceProvider.GetRequiredService<IThirdTimeModuleAccess>().AcquireWriteAsync(default);
            var disable = owner.PutAsJsonAsync(platform, new SetThirdTimeModule(false, enabled.Version));
            await Task.Delay(150);
            Assert.False(disable.IsCompleted);
            await lease.DisposeAsync();
            (await disable.WaitAsync(TimeSpan.FromSeconds(10))).EnsureSuccessStatusCode();
        }
        var response = await owner.GetAsync(path);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var readOnly = (await response.Content.ReadFromJsonAsync<ThirdTimeView>())!;
        Assert.Equal(10.01m, readOnly.Accounts!.Total);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync(purchases, purchase with { ExpectedVersion = 4 })).StatusCode);
        Assert.False(readOnly.Enabled); Assert.Equal(3, readOnly.History.Count);
        Assert.Equal("Nombre corregido", Assert.Single(readOnly.Guests).Name);
        Assert.Contains(readOnly.History, r => r.Name == "Invitado sin cuenta" && !r.Attended);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PutAsJsonAsync(path, command with { ExpectedVersion = 3, Reason = "Cambio" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync(path + "/guests", correction with { ExpectedVersion = 3 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PutAsJsonAsync(path + $"/guests/{guestId}", correction with { ExpectedVersion = 3 })).StatusCode);
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TournamentDbContext>();
            Assert.False(await db.Set<TournamentManager.Domain.Finance.TournamentLedger>().AnyAsync(l => l.TournamentId == seed.TournamentId));
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            Assert.True((await users.RemoveFromRoleAsync((await users.FindByIdAsync(accountId.ToString()))!, "TournamentOrganizer")).Succeeded);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(path)).StatusCode);
    }

    [PostgresFact]
    public async Task ConcurrentCreationAndGuestCorrectionsRollbackLosingRevision()
    {
        using var factory = AccountTestFactory.Create(); using var owner = factory.CreateClient(); using var other = factory.CreateClient();
        var seed = await PostgresTournamentStartTests.Seed(factory, owner, other);
        using (var a = factory.Services.CreateInitialClientScope())
        using (var b = factory.Services.CreateInitialClientScope())
        {
            var first = ThirdTimeEvent.Create(seed.TournamentId); var second = ThirdTimeEvent.Create(seed.TournamentId);
            first.Record(null, "Cena", "Club", null, null, false, null, 0, seed.OwnerId, DateTimeOffset.UtcNow);
            second.Record(null, "Duplicada", null, null, null, false, null, 0, seed.OwnerId, DateTimeOffset.UtcNow);
            await a.ServiceProvider.GetRequiredService<IThirdTimeStore>().SaveAsync(first, true, default);
            await Assert.ThrowsAsync<ThirdTimeConflictException>(() => b.ServiceProvider.GetRequiredService<IThirdTimeStore>().SaveAsync(second, true, default));
        }
        var guest = Guid.NewGuid();
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IThirdTimeStore>();
            var value = (await store.FindAsync(seed.TournamentId, default))!;
            value.Record(guest, "Ana", null, null, "Unknown", false, null, 1, seed.OwnerId, DateTimeOffset.UtcNow);
            await store.SaveAsync(value, false, default);
        }
        using (var a = factory.Services.CreateInitialClientScope())
        using (var b = factory.Services.CreateInitialClientScope())
        {
            var storeA = a.ServiceProvider.GetRequiredService<IThirdTimeStore>(); var storeB = b.ServiceProvider.GetRequiredService<IThirdTimeStore>();
            var first = (await storeA.FindAsync(seed.TournamentId, default))!; var second = (await storeB.FindAsync(seed.TournamentId, default))!;
            first.Record(guest, "Ana", null, null, "Yes", true, "Llegó", 2, seed.OwnerId, DateTimeOffset.UtcNow);
            second.Record(guest, "Ana", null, null, "No", false, "No viene", 2, seed.OwnerId, DateTimeOffset.UtcNow);
            await storeA.SaveAsync(first, false, default);
            await Assert.ThrowsAsync<ThirdTimeConflictException>(() => storeB.SaveAsync(second, false, default));
        }
        using var check = factory.Services.CreateInitialClientScope();
        var persisted = (await check.ServiceProvider.GetRequiredService<IThirdTimeStore>().FindAsync(seed.TournamentId, default))!;
        Assert.Equal(3, persisted.Revisions.Count);
        Assert.Equal("Yes", persisted.Revisions.MaxBy(r => r.Number)!.Response);
        Assert.DoesNotContain(persisted.Revisions, r => r.Name == "Duplicada" || r.Reason == "No viene");
    }
}
