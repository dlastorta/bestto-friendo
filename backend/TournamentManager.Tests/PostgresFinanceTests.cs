using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Clients;
using TournamentManager.Application.Features.Finance;
using TournamentManager.Domain.Clients;
using TournamentManager.Domain.Finance;
using TournamentManager.Infrastructure.Persistence;
using Xunit;

namespace TournamentManager.Tests;

// Finanzas y tercer tiempo comparten la versión y el historial del cliente inicial.
[Collection("Initial client modules")]
public sealed partial class PostgresFinanceTests
{
    [PostgresFact]
    public async Task OwnerOnlyManualFinancePreservesHistoryAndDisabledModuleIsReadOnly()
    {
        using var factory = AccountTestFactory.Create();
        using var owner = factory.CreateClient(); using var player = factory.CreateClient();
        var seed = await PostgresTournamentStartTests.Seed(factory, owner, player);
        Guid accountId;
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TournamentDbContext>();
            accountId = (await db.Players.SingleAsync(p => p.Id == seed.OwnerId)).AccountId!.Value;
        }
        var platformPath = $"/api/platform/clients/{Client.InitialId}/finance";
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/platform/clients")).StatusCode);
        factory.Services.GetRequiredService<IConfiguration>()["Platform:AdministratorAccountIds:0"] = accountId.ToString();
        var list = (await owner.GetFromJsonAsync<ClientView[]>("/api/platform/clients"))!;
        var initial = list.Single(c => c.Id == Client.InitialId);
        var enable = await owner.PutAsJsonAsync(platformPath, new SetFinanceModule(true, initial.Version));
        enable.EnsureSuccessStatusCode();
        var enabled = (await enable.Content.ReadFromJsonAsync<ClientView>())!;
        var path = $"/api/tournaments/{seed.TournamentId}/finance";
        Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync(path)).StatusCode);
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TournamentDbContext>();
            var otherId = (await db.Players.SingleAsync(p => p.Id == seed.PlayerId)).AccountId!.Value;
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(otherId.ToString()))!, "TournamentOrganizer")).Succeeded);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(path)).StatusCode);
        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(path, new ConfigureFinance("ARS", 100, 0))).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(owner);
        (await owner.PutAsJsonAsync(path, new ConfigureFinance("ARS", 100, 0))).EnsureSuccessStatusCode();
        var entry = new RecordFinanceEntry("Payment", seed.PlayerId, 120, "", "Pago presencial", 1);
        var paid = await owner.PostAsJsonAsync(path + "/entries", entry);
        paid.EnsureSuccessStatusCode();
        var view = (await paid.Content.ReadFromJsonAsync<FinanceView>())!;
        Assert.Equal(20, view.Participants.Single(p => p.Balance.PlayerId == seed.PlayerId).Balance.Credit);
        Assert.Equal(120, view.Income);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(path + "/entries", entry)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(path, new ConfigureFinance("USD", 2, 2))).StatusCode);

        // The registry row lock makes disable wait until an already admitted write finishes.
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var lease = await scope.ServiceProvider.GetRequiredService<IClientModuleAccess>().AcquireFinanceWriteAsync(default);
            var disable = owner.PutAsJsonAsync(platformPath, new SetFinanceModule(false, enabled.Version));
            await Task.Delay(150);
            Assert.False(disable.IsCompleted);
            await lease.DisposeAsync();
            (await disable.WaitAsync(TimeSpan.FromSeconds(10))).EnsureSuccessStatusCode();
        }
        var readOnly = (await owner.GetFromJsonAsync<FinanceView>(path))!;
        Assert.False(readOnly.Enabled);
        Assert.Equal(120, readOnly.Income);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync(path + "/entries", entry with { ExpectedVersion = 2 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync(path + $"/entries/{view.Entries.Single().Id}/void", new VoidFinanceEntry("Error", 2))).StatusCode);
        var current = (await owner.GetFromJsonAsync<ClientView[]>("/api/platform/clients"))!.Single(c => c.Id == Client.InitialId);
        (await owner.PutAsJsonAsync(platformPath, new SetFinanceModule(true, current.Version))).EnsureSuccessStatusCode();
        (await owner.PostAsJsonAsync(path + $"/entries/{view.Entries.Single().Id}/void", new VoidFinanceEntry("Pago duplicado", 2))).EnsureSuccessStatusCode();
        var corrected = (await owner.GetFromJsonAsync<FinanceView>(path))!;
        Assert.Equal(0, corrected.Income);
        Assert.Equal("Pago duplicado", Assert.Single(corrected.Entries).VoidReason);
        Assert.Equal(100, corrected.Participants.Single(p => p.Balance.PlayerId == seed.PlayerId).Balance.Due);
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            Assert.True((await users.RemoveFromRoleAsync((await users.FindByIdAsync(accountId.ToString()))!, "TournamentOrganizer")).Succeeded);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(path)).StatusCode);
    }

    [PostgresFact]
    public async Task ConcurrentLedgerWritesCannotBothCommit()
    {
        using var factory = AccountTestFactory.Create();
        using var owner = factory.CreateClient(); using var player = factory.CreateClient();
        var seed = await PostgresTournamentStartTests.Seed(factory, owner, player);
        using var a = factory.Services.CreateInitialClientScope(); using var b = factory.Services.CreateInitialClientScope();
        var storeA = a.ServiceProvider.GetRequiredService<ITournamentFinance>();
        var storeB = b.ServiceProvider.GetRequiredService<ITournamentFinance>();
        var first = TournamentLedger.Create(seed.TournamentId, "ARS", 100);
        await storeA.SaveAsync(first, true, default);
        var second = (await storeB.FindAsync(seed.TournamentId, default))!;
        first.Add("Payment", seed.PlayerId, 20, "", "Primero", 1, seed.OwnerId, DateTimeOffset.UtcNow);
        second.Add("Payment", seed.PlayerId, 30, "", "Segundo", 1, seed.OwnerId, DateTimeOffset.UtcNow);
        await storeA.SaveAsync(first, false, default);
        await Assert.ThrowsAsync<FinanceConflictException>(() => storeB.SaveAsync(second, false, default));
        using var check = factory.Services.CreateInitialClientScope();
        var persisted = (await check.ServiceProvider.GetRequiredService<ITournamentFinance>().FindAsync(seed.TournamentId, default))!;
        Assert.Equal(20, persisted.Income);
        Assert.Single(persisted.Entries);
    }
}
