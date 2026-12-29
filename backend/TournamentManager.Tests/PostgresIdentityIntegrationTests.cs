using Microsoft.AspNetCore.TestHost;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Identity;
using Xunit;

namespace TournamentManager.Tests;

public sealed class PostgresIdentityIntegrationTests
{
    private sealed class CountingHasher : PasswordHasher<IdentityUser<Guid>>
    {
        public int Checks { get; private set; }
        public override PasswordVerificationResult VerifyHashedPassword(IdentityUser<Guid> user, string hash, string supplied)
        {
            Checks++;
            return base.VerifyHashedPassword(user, hash, supplied);
        }
    }

    [PostgresFact]
    public async Task MissingAccountStillChecksOnePasswordHash()
    {
        var hasher = new CountingHasher();
        using var original = AccountTestFactory.Create();
        using var factory = original.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddSingleton<IPasswordHasher<IdentityUser<Guid>>>(hasher)));
        using var scope = factory.Services.CreateInitialClientScope();
        var accounts = scope.ServiceProvider.GetRequiredService<IAccountAccess>();
        Assert.Null(await accounts.AuthenticateAsync($"missing-{Guid.NewGuid():N}@example.test", "wrong password", default));
        Assert.Equal(1, hasher.Checks);
        Assert.Null(await accounts.AuthenticateAsync(null, "wrong password", default));
        Assert.Equal(2, hasher.Checks);
    }

    [PostgresFact]
    public async Task AccountsPersist_EnforceUniqueEmail_LockoutAndCatalogRole()
    {

        using var factory = AccountTestFactory.Create();
        var subject = Guid.NewGuid().ToString();
        using var client = factory.CreateClient();
        var email = $"player-{Guid.NewGuid():N}@example.test";
        await IdentityEndpointsTests.RegisterAndLogin(client, email, "Jugador", factory);
        Assert.Equal("Jugador", (await client.GetFromJsonAsync<PlayerProfile>("/api/me"))!.DisplayName);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/games", new { })).StatusCode);

        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            var user = await users.FindByEmailAsync(email);
            Assert.NotNull(user);
            Assert.True((await users.AddLoginAsync(user, new("Google", subject, "test"))).Succeeded);
            Assert.NotNull(user.PasswordHash);
            Assert.NotEqual("a long password", user.PasswordHash);
            Assert.True((await users.AddToRoleAsync(user, "CatalogAdmin")).Succeeded);
        }

        Assert.True((await client.GetFromJsonAsync<PlayerProfile>("/api/me"))!.CanManageCatalog);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/games", new
        {
            name = $"Admin-{Guid.NewGuid():N}", factions = new[] { "Azul" }, minimumFactions = 1, maximumFactions = 1
        })).StatusCode);
        using var other = factory.CreateClient();
        await IdentityTestSupport.SetCsrfAsync(other);
        Assert.Equal(HttpStatusCode.Conflict, (await other.PostAsJsonAsync("/api/auth/register",
            new RegisterAccount(email.ToUpperInvariant(), "a long password", "Duplicado"))).StatusCode);
        for (var attempt = 0; attempt < 5; attempt++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await other.PostAsJsonAsync("/api/auth/login",
                new LoginAccount(email, "wrong password"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.PostAsJsonAsync("/api/auth/login",
            new LoginAccount(email, "a long password"))).StatusCode);
        Assert.True((await client.GetFromJsonAsync<PlayerProfile>("/api/me"))!.CanManageCatalog);
        using var locked = factory.Services.CreateInitialClientScope();
        var manager = locked.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        var account = (await manager.FindByEmailAsync(email))!;
        Assert.True(await manager.IsLockedOutAsync(account));
        var external = locked.ServiceProvider.GetRequiredService<IExternalAccounts>();
        Assert.Null(await external.GoogleAsync(subject, email, true, null, null, default));
        Assert.True((await manager.RemoveFromRoleAsync(account, "CatalogAdmin")).Succeeded);
        Assert.False((await client.GetFromJsonAsync<PlayerProfile>("/api/me"))!.CanManageCatalog);
        account.EmailConfirmed = false;
        Assert.True((await manager.UpdateAsync(account)).Succeeded);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/me")).StatusCode);
        Assert.Null(await locked.ServiceProvider.GetRequiredService<IAccountAccess>().FindAccountAsync(Guid.NewGuid(), default));
    }
}
