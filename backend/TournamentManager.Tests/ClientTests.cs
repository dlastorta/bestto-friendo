using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TournamentManager.Api.Features.Clients;
using TournamentManager.Application.Features.Clients;
using TournamentManager.Domain.Clients;
using TournamentManager.Infrastructure.Persistence;
using Xunit;

namespace TournamentManager.Tests;

public sealed class ClientTests
{
    [Fact]
    public void SessionBindingRejectsOtherClientsAndKeepsLegacySessionsOnlyInInitialClient()
    {
        var initial = new CurrentClient();
        initial.Select(ClientScope.Initial("http://localhost:5173"));
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], "test"));
        Assert.True(ClientEndpoints.Matches(principal, initial));
        var current = new CurrentClient();
        current.Select(new(Guid.NewGuid(), "Otro", "https://other.example.test", "Client_other"));
        Assert.False(ClientEndpoints.Matches(principal, current));
        ClientEndpoints.Bind(principal, current);
        Assert.True(ClientEndpoints.Matches(principal, current));
        Assert.False(ClientEndpoints.Matches(principal, initial));
    }

    [Fact]
    public void UnselectedClientFailsClosedAndCannotBeSwitchedWithinAScope()
    {
        var current = new CurrentClient();
        Assert.False(current.IsSelected);
        Assert.Throws<ClientNotSelectedException>(() => current.Scope);
        Assert.Throws<ClientNotSelectedException>(() => current.IsInitial);
        var initial = ClientScope.Initial("http://localhost:5173");
        current.Select(initial);
        current.Select(initial);
        Assert.Throws<InvalidOperationException>(() =>
            current.Select(new(Guid.NewGuid(), "Otro", "https://other.example.test", "Client_other")));
        Assert.True(current.IsInitial);
    }

    [Fact]
    public void ScopesOutsideHttpCannotOpenAClientDatabaseWithoutChoosingIt()
    {
        using var factory = AccountTestFactory.Create();
        using var scope = factory.Services.CreateScope();
        Assert.Throws<ClientNotSelectedException>(() => scope.ServiceProvider.GetRequiredService<TournamentDbContext>());
    }

    [Fact]
    public async Task RouteTableAnswersUnknownHostsFromMemoryAndRefreshesOnInvalidationOrExpiry()
    {
        var time = new ManualTime();
        var table = new ClientRouteTable(time);
        var directory = new CountingDirectory();
        var tenant = new ClientScope(Guid.NewGuid(), "Empresa", "https://tenant.example.test", "Client_tenant", "tenant_db");
        directory.Routes = [new("tenant.example.test", tenant)];

        for (var i = 0; i < 50; i++)
            Assert.Null(await table.FindAsync($"random-{i}.example.test", () => directory, default));
        Assert.Equal(tenant, await table.FindAsync("TENANT.example.test", () => directory, default));
        Assert.Equal(1, directory.Reads);

        var added = new ClientScope(Guid.NewGuid(), "Nueva", "https://new.example.test", "Client_new", "new_db");
        directory.Routes = [.. directory.Routes, new("new.example.test", added)];
        Assert.Null(await table.FindAsync("new.example.test", () => directory, default));
        table.Invalidate();
        Assert.Equal(added, await table.FindAsync("new.example.test", () => directory, default));
        Assert.Equal(2, directory.Reads);

        time.Now += ClientRouteTable.RefreshInterval;
        await table.FindAsync("tenant.example.test", () => directory, default);
        Assert.Equal(3, directory.Reads);
    }

    [Fact]
    public async Task UnknownHostsAreRejectedWhileHealthProbesByIpReachThePlatform()
    {
        using var factory = AccountTestFactory.Create().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IClientDirectory>();
            services.AddScoped<IClientDirectory, CountingDirectory>();
        }));
        using var unknown = factory.CreateClient(new() { BaseAddress = new Uri("http://10.20.30.40") });
        Assert.Equal(HttpStatusCode.NotFound, (await unknown.GetAsync("/api/games")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await unknown.GetAsync("/api/health/live")).StatusCode);
    }

    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class CountingDirectory : IClientDirectory
    {
        public IReadOnlyList<ClientRoute> Routes { get; set; } = [];
        public int Reads { get; private set; }
        public Task<IReadOnlyList<ClientRoute>> ListRoutesAsync(CancellationToken ct) { Reads++; return Task.FromResult(Routes); }
        public Task<IReadOnlyList<Client>> ListAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<Client?> FindAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task AddAsync(Client client, CancellationToken ct) => throw new NotSupportedException();
        public Task SaveAsync(Client client, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact]
    public void ModuleChangesAreVersionedAndAuditedWithoutDuplicatingNoOps()
    {
        var client = Client.Create("Empresa", "https://tenant.example.test", "Client_tenant");
        var actor = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        client.SetFinance(true, 0, actor, now);
        client.SetFinance(true, 1, actor, now);
        Assert.Single(client.Changes);
        Assert.Throws<ClientConflictException>(() => client.SetFinance(false, 0, actor, now));
        client.SetFinance(false, 1, actor, now.AddHours(1));
        Assert.False(client.FinanceEnabled);
        Assert.Equal(new[] { true, false }, client.Changes.Select(c => c.Enabled));
        Assert.All(client.Changes, c => Assert.Equal(actor, c.ActorAccountId));
    }

    [Theory]
    [InlineData("https://user:pass@example.test")]
    [InlineData("https://example.test/path")]
    [InlineData("https://example.test?client=other")]
    [InlineData("file:///test")]
    public void ClientOriginsCannotContainCredentialsPathsOrQueries(string origin) =>
        Assert.Throws<ClientRuleException>(() => Client.Create("Cliente", origin, "Client_test"));
}
