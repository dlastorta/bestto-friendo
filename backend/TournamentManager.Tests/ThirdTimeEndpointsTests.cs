using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TournamentManager.Application.Features.Identity;
using TournamentManager.Application.Features.ThirdTime;
using TournamentManager.Application.Features.Tournaments;
using TournamentManager.Domain.ThirdTime;
using TournamentManager.Domain.Tournaments;
using Xunit;

namespace TournamentManager.Tests;

public sealed class ThirdTimeEndpointsTests
{
    [Fact]
    public async Task ControlledDependenciesEnforceSessionOwnershipCsrfAndRevokedRole()
    {
        var accounts = new IdentityEndpointsTests.FakeAccounts { TournamentOrganizer = true };
        var drafts = new Drafts(); var store = new Store(); var modules = new Modules();
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAccountAccess>(); services.RemoveAll<IPlayerProfiles>(); services.RemoveAll<ITournamentDrafts>();
            services.RemoveAll<IThirdTimeStore>(); services.RemoveAll<IThirdTimeModuleAccess>();
            services.AddSingleton<IAccountAccess>(accounts); services.AddSingleton<IPlayerProfiles>(accounts);
            services.AddSingleton<ITournamentDrafts>(drafts); services.AddSingleton<IThirdTimeStore>(store); services.AddSingleton<IThirdTimeModuleAccess>(modules);
        }));
        using var owner = factory.CreateClient(); using var other = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.GetAsync($"/api/tournaments/{Guid.NewGuid()}/third-time")).StatusCode);
        await IdentityEndpointsTests.RegisterAndLogin(owner, "organizer@example.test", "Organizador");
        await IdentityEndpointsTests.RegisterAndLogin(other, "other@example.test", "Otro");
        var ownerId = (await owner.GetFromJsonAsync<PlayerProfile>("/api/me"))!.Id;
        var tournament = Tournament.CreateDraft(ownerId, Guid.NewGuid(), "Copa");
        await drafts.AddAsync(tournament, default);
        var path = $"/api/tournaments/{tournament.Id}/third-time";
        var command = new SaveThirdTime("Cena", "Club", null, null, 0);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync(path, command)).StatusCode);
        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(path, command)).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(owner);
        (await owner.PutAsJsonAsync(path, command)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(path, command with { ExpectedVersion = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PutAsJsonAsync(path, command)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PutAsJsonAsync(path + $"/guests/{Guid.NewGuid()}",
            new SaveThirdTimeGuest("No existe", "Yes", false, "Cambio", 1))).StatusCode);
        modules.Enabled = false;
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PutAsJsonAsync(path, command)).StatusCode);
        var readOnly = (await owner.GetFromJsonAsync<ThirdTimeView>(path))!;
        Assert.False(readOnly.Enabled); Assert.Single(readOnly.History);
        Assert.Equal(ownerId, readOnly.Event!.ActorPlayerId);
        accounts.TournamentOrganizer = false;
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PutAsJsonAsync(path, command)).StatusCode);
    }
    private sealed class Store : IThirdTimeStore
    {
        private ThirdTimeEvent? value;
        public Task<ThirdTimeEvent?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(value?.TournamentId == id ? value : null);
        public Task SaveAsync(ThirdTimeEvent item, bool isNew, CancellationToken ct) { value = item; return Task.CompletedTask; }
    }
    private sealed class Modules : IThirdTimeModuleAccess, IAsyncDisposable
    {
        public bool Enabled = true;
        public Task<bool> EnabledAsync(CancellationToken ct) => Task.FromResult(Enabled);
        public Task<IAsyncDisposable> AcquireWriteAsync(CancellationToken ct) => Enabled
            ? Task.FromResult<IAsyncDisposable>(this) : throw new ThirdTimeReadOnlyException();
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
    private sealed class Drafts : ITournamentDrafts
    {
        private Tournament? value;
        public Task SaveAsync(Tournament tournament, CancellationToken ct) => Task.CompletedTask;
        public Task AddAsync(Tournament tournament, CancellationToken ct) { value = tournament; return Task.CompletedTask; }
        public Task<Tournament?> FindOwnedAsync(Guid id, Guid owner, CancellationToken ct) =>
            Task.FromResult(value?.Id == id && value.OrganizerPlayerId == owner ? value : null);
        public Task<IReadOnlyList<Tournament>> ListOwnedAsync(Guid owner, Guid? gameId, CancellationToken ct) => throw new NotSupportedException();
    }
}
