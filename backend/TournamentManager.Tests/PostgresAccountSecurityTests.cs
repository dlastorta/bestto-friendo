using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Identity;
using Xunit;

namespace TournamentManager.Tests;

public sealed class PostgresAccountSecurityTests
{
    private static EmailToken Token(TestMailbox mailbox, string email)
    {
        var body = mailbox.Messages.Last(m => m.Email == email).Body;
        var link = body.Split('\n').Single(line => line.StartsWith("http"));
        var query = QueryHelpers.ParseQuery(link[(link.IndexOf('?') + 1)..]);
        return new(query["email"], query["token"]);
    }

    [PostgresFact]
    public Task InvitedBetaUsesMailboxProofBeforeOrganizerAccess() => ExerciseInvitation(false);

    [PostgresFact]
    public Task InvitedBetaActivatesOnceWithOneEmail() => ExerciseInvitation(true);

    private static async Task ExerciseInvitation(bool activate)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            DataProtectionProvider.Create(directory).CreateProtector("test").Protect("test");
            File.Move(Assert.Single(directory.GetFiles("*.xml")).FullName, Path.Combine(directory.FullName, "beta-key.xml"));
            var mailbox = new TestMailbox();
            const string origin = "https://besttofriendo.com";
            var key = Guid.NewGuid().ToString("N");
            var email = $"invited-{Guid.NewGuid():N}@example.test";
            using var factory = AccountTestFactory.Create(mailbox).WithWebHostBuilder(b =>
            {
                b.UseEnvironment("Staging");
                b.UseSetting("Accounts:PublicBaseUrl", origin);
                b.UseSetting("Deployment:PrivatePages", "true");
                b.UseSetting("Deployment:OrganizerBeta", "true");
                b.UseSetting("Deployment:KeyDirectory", directory.FullName);
                b.UseSetting("Deployment:PagesKey", key);
                b.UseSetting("Deployment:InvitedEmail", "owner@example.test");
                b.UseSetting("Deployment:InvitedOrganizers", email);
                b.UseSetting("Accounts:EmailProvider", "Resend");
                b.UseSetting("Accounts:Resend:ApiKey", "test-key");
            });
            using var client = factory.CreateClient(new() { BaseAddress = new("https://render.example.test") });
            client.DefaultRequestHeaders.Add("Origin", origin);
            client.DefaultRequestHeaders.Add("X-Pages-Key", key);
            await IdentityTestSupport.SetCsrfAsync(client);
            (await client.PostAsJsonAsync("/api/auth/confirmation", new EmailRequest("outside@example.test"))).EnsureSuccessStatusCode();
            Assert.Empty(mailbox.Messages);
            var login = new LoginAccount(email, "new test password");
            (await client.PostAsJsonAsync("/api/auth/confirmation", login)).EnsureSuccessStatusCode();
            Assert.Contains(origin + "/#account-confirm", Assert.Single(mailbox.Messages).Body);
            if (activate)
            {
                var input = new ResetAccountPassword(email, Token(mailbox, email).Token, login.Password);
                async Task<HttpStatusCode> Attempt(ResetAccountPassword body) =>
                    (await client.PostAsJsonAsync("/api/auth/activate", body)).StatusCode;
                Assert.Equal(HttpStatusCode.BadRequest, await Attempt(input with { Password = "short" }));
                Assert.Equal(HttpStatusCode.BadRequest, await Attempt(input with { Token = "invalid" }));
                Assert.Equal(HttpStatusCode.BadRequest, await Attempt(input with { Email = "outside@example.test" }));
                Assert.Equal(HttpStatusCode.NoContent, await Attempt(input));
                Assert.Equal(HttpStatusCode.BadRequest, await Attempt(input with { Password = "different password" }));
                Assert.Single(mailbox.Messages);
            }
            else
            {
                (await client.PostAsJsonAsync("/api/auth/confirm-email", Token(mailbox, email))).EnsureSuccessStatusCode();
                Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", login)).StatusCode);
                (await client.PostAsJsonAsync("/api/auth/recovery", new EmailRequest(email))).EnsureSuccessStatusCode();
                await mailbox.WaitForCountAsync(2);
                (await client.PostAsJsonAsync("/api/auth/reset-password", new ResetAccountPassword(email, Token(mailbox, email).Token, login.Password))).EnsureSuccessStatusCode();
            }
            (await client.PostAsJsonAsync("/api/auth/login", login)).EnsureSuccessStatusCode();
            var profile = await client.GetFromJsonAsync<PlayerProfile>("/api/me");
            Assert.True(profile!.CanManageCatalog && profile.CanOrganizeTournaments);
            (await client.GetAsync("/api/decks")).EnsureSuccessStatusCode();
            (await client.GetAsync("/api/registrations")).EnsureSuccessStatusCode();
        }
        finally { directory.Delete(true); }
    }

    [PostgresFact]
    public async Task ConfirmationAndResetRequirePurposeCorrectTokens_AndResetRevokesEverySession()
    {
        var mailbox = new TestMailbox(); using var factory = AccountTestFactory.Create(mailbox);
        using var client = factory.CreateClient(); using var second = factory.CreateClient();
        var email = $"security-{Guid.NewGuid():N}@example.test";
        await IdentityTestSupport.SetCsrfAsync(client);
        (await client.PostAsJsonAsync("/api/auth/register", new RegisterAccount(email, "a long password", "Cuenta segura"))).EnsureSuccessStatusCode();
        Assert.Single(mailbox.Messages);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new LoginAccount(email, "a long password"))).StatusCode);
        var confirmation = Token(mailbox, email);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/reset-password", new ResetAccountPassword(email, confirmation.Token, "a new long password"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/confirm-email", confirmation with { Email = "other@example.test" })).StatusCode);
        (await client.PostAsJsonAsync("/api/auth/confirm-email", confirmation)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/confirm-email", confirmation)).StatusCode);
        foreach (var browser in new[] { client, second })
        {
            await IdentityTestSupport.SetCsrfAsync(browser);
            (await browser.PostAsJsonAsync("/api/auth/login", new LoginAccount(email, "a long password"))).EnsureSuccessStatusCode();
            await IdentityTestSupport.SetCsrfAsync(browser);
        }
        var before = await client.GetFromJsonAsync<PlayerProfile>("/api/me");
        (await client.PostAsJsonAsync("/api/auth/recovery", new EmailRequest(email))).EnsureSuccessStatusCode();
        await mailbox.WaitForCountAsync(2);
        var reset = Token(mailbox, email);
        (await client.PostAsJsonAsync("/api/auth/reset-password", new ResetAccountPassword(email, reset.Token, "a new long password"))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/me")).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(client);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/reset-password", new ResetAccountPassword(email, reset.Token, "another long password"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new LoginAccount(email, "a long password"))).StatusCode);
        (await client.PostAsJsonAsync("/api/auth/login", new LoginAccount(email, "a new long password"))).EnsureSuccessStatusCode();
        Assert.Equal(before!.Id, (await client.GetFromJsonAsync<PlayerProfile>("/api/me"))!.Id);
        await IdentityTestSupport.SetCsrfAsync(client);
        var sent = mailbox.Messages.Count;
        var missing = await client.PostAsJsonAsync("/api/auth/recovery", new EmailRequest("missing@example.test"));
        Assert.Equal(HttpStatusCode.NoContent, missing.StatusCode); Assert.Equal(sent, mailbox.Messages.Count);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/recovery", new EmailRequest(email))).StatusCode);
    }

    [PostgresFact]
    public async Task GoogleCannotMergeByEmailOrMoveLinks_AndRecoveryEnablesSafeUnlink()
    {
        var mailbox = new TestMailbox(); using var factory = AccountTestFactory.Create(mailbox);
        using var local = factory.CreateClient(); var email = $"local-{Guid.NewGuid():N}@example.test";
        await IdentityEndpointsTests.RegisterAndLogin(local, email, "Local", factory);
        Guid localId;
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            localId = (await users.FindByEmailAsync(email))!.Id;
        }
        async Task<AuthenticatedAccount?> Google(string subject, string address, bool verified = true, Guid? owner = null)
        {
            using var scope = factory.Services.CreateInitialClientScope();
            return await scope.ServiceProvider.GetRequiredService<IExternalAccounts>().GoogleAsync(subject, address, verified, "Google jugador", owner, default);
        }
        var subject = Guid.NewGuid().ToString();
        Assert.Null(await Google(subject, email));
        Assert.Null(await Google(subject, email, false, localId));
        var linked = await Google(subject, email, true, localId);
        Assert.Equal(localId, linked!.Id); Assert.Equal(localId, (await Google(subject, email))!.Id);
        var otherEmail = $"google-{Guid.NewGuid():N}@example.test";
        var otherSubject = Guid.NewGuid().ToString();
        var created = await Google(otherSubject, otherEmail);
        Assert.NotNull(created); Assert.False(created.CanManageCatalog); Assert.False(created.CanOrganizeTournaments);
        Assert.Null(await Google(subject, email, true, created.Id));
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var accounts = scope.ServiceProvider.GetRequiredService<IExternalAccounts>();
            Assert.False(await accounts.UnlinkGoogleAsync(created.Id, default));
            Assert.Equal(new AccountMethods(false, true), await accounts.MethodsAsync(created.Id, default));
            await scope.ServiceProvider.GetRequiredService<IAccountRecovery>().RequestAsync(otherEmail, true, default);
        }
        var token = Token(mailbox, otherEmail);
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<IAccountRecovery>().ResetAsync(otherEmail, token.Token, "a new long password", default));
        }
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var accounts = scope.ServiceProvider.GetRequiredService<IExternalAccounts>();
            Assert.True(await accounts.UnlinkGoogleAsync(created.Id, default));
            Assert.Equal(new AccountMethods(true, false), await accounts.MethodsAsync(created.Id, default));
        }
    }

    [PostgresFact]
    public async Task UnverifiedExistingAccountsAndExpiredTokensCannotAuthenticate()
    {
        using var factory = AccountTestFactory.Create();
        using var scope = factory.Services.CreateInitialClientScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        var email = $"legacy-{Guid.NewGuid():N}@example.test";
        var user = new IdentityUser<Guid> { Id = Guid.NewGuid(), Email = email, UserName = email };
        Assert.True((await users.CreateAsync(user, "a long password")).Succeeded);
        var accounts = scope.ServiceProvider.GetRequiredService<IAccountAccess>();
        Assert.Null(await accounts.AuthenticateAsync(email, "a long password", default));
        Assert.Null(await accounts.FindAccountAsync(user.Id, default));
        // Identity validates issue time against its configured lifetime, without wall-clock sleeps.
        var options = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<DataProtectionTokenProviderOptions>>();
        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        var original = options.Value.TokenLifespan;
        try { options.Value.TokenLifespan = TimeSpan.FromSeconds(-1); Assert.False((await users.ConfirmEmailAsync(user, token)).Succeeded); }
        finally { options.Value.TokenLifespan = original; }
    }
}
