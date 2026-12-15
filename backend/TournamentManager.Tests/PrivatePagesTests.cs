using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Identity;
using TournamentManager.Domain.Players;
using Xunit;

namespace TournamentManager.Tests;

public class PrivatePagesTests
{
    [Fact]
    public async Task BetaRequiresInvitedOrganizerAndKeepsRegistrationAndPublishingClosed()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            DataProtectionProvider.Create(directory).CreateProtector("test").Protect("test");
            File.Move(Assert.Single(directory.GetFiles("*.xml")).FullName, Path.Combine(directory.FullName, "beta-key.xml"));
            const string origin = "https://site.example.test";
            var key = Guid.NewGuid().ToString("N");
            var accounts = new IdentityEndpointsTests.FakeAccounts();
            await accounts.RegisterAsync("ana@example.test", "a long password", Player.Create(Guid.NewGuid(), "Ana"), default);
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Staging");
                builder.UseSetting("Accounts:PublicBaseUrl", origin);
                builder.UseSetting("ConnectionStrings:TournamentDb", "Host=localhost;Database=unused");
                builder.UseSetting("Deployment:PrivatePages", "true");
                builder.UseSetting("Deployment:OrganizerBeta", "true");
                builder.UseSetting("Deployment:KeyDirectory", directory.FullName);
                builder.UseSetting("Deployment:PagesKey", key);
                builder.UseSetting("Deployment:InvitedEmail", "ana@example.test");
                builder.UseSetting("Accounts:EmailProvider", "Resend");
                builder.UseSetting("Accounts:Resend:ApiKey", "test-key");
                builder.ConfigureTestServices(services => services.AddSingleton<IAccountAccess>(accounts));
            });
            using var client = factory.CreateClient(new() { BaseAddress = new("https://render.example.test") });
            client.DefaultRequestHeaders.Add("Origin", origin);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/games")).StatusCode);
            client.DefaultRequestHeaders.Add("X-Pages-Key", key);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/games")).StatusCode);
            await IdentityTestSupport.SetCsrfAsync(client);
            foreach (var path in new[] { "/api/auth/register", $"/api/tournaments/{Guid.NewGuid()}/publication",
                $"/api/tournaments/{Guid.NewGuid()}/registration-link", "/api/auth/google/start" })
                Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(path, new {})).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/recovery", new EmailRequest("other@example.test"))).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/login", new LoginAccount("ana@example.test", "a long password"))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/tournaments")).StatusCode);
            accounts.TournamentOrganizer = true;
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/tournaments", new {})).StatusCode);
        }
        finally { directory.Delete(true); }
    }

    [Fact]
    public async Task OnlyInvitedSessionThroughPages_WithOriginAndCsrf()
    {
        const string origin = "https://site.example.test";
        var key = Guid.NewGuid().ToString("N");
        var accounts = new IdentityEndpointsTests.FakeAccounts();
        foreach (var email in new[] { "ana@example.test", "bob@example.test" })
            await accounts.RegisterAsync(email, "a long password", Player.Create(Guid.NewGuid(), "Ana"), default);
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Staging");
            builder.UseSetting("Accounts:PublicBaseUrl", origin);
            builder.UseSetting("ConnectionStrings:TournamentDb", "Host=localhost;Database=unused");
            builder.UseSetting("Deployment:HealthOnly", "true");
            builder.UseSetting("Deployment:PrivatePages", "true");
            builder.UseSetting("Deployment:PagesKey", key);
            builder.UseSetting("Deployment:InvitedEmail", "ana@example.test");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IAccountAccess>(accounts);
                services.AddSingleton<IPlayerProfiles>(accounts);
            });
        });
        using var client = factory.CreateClient(new() { BaseAddress = new("https://render.example.test") });
        Task<HttpResponseMessage> Login(string email) =>
            client.PostAsJsonAsync("/api/auth/login", new LoginAccount(email, "a long password"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/auth/csrf")).StatusCode);
        client.DefaultRequestHeaders.Add("X-Pages-Key", key);
        Assert.Equal(HttpStatusCode.NotFound, (await Login("ana@example.test")).StatusCode);
        client.DefaultRequestHeaders.Add("Origin", origin);
        Assert.Equal(HttpStatusCode.BadRequest, (await Login("ana@example.test")).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(client);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/auth/register", new {})).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login("bob@example.test")).StatusCode);
        var login = await Login("ana@example.test");
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie")).ToLowerInvariant();
        foreach (var attribute in new[] { "__host-bfsession=", "path=/", "secure", "httponly", "samesite=lax" })
            Assert.Contains(attribute, cookie);
        Assert.DoesNotContain("domain=", cookie);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/platform/clients")).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(client);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/logout", new {})).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/me")).StatusCode);
    }
}
