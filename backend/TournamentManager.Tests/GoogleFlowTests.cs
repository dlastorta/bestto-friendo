using Microsoft.AspNetCore.Hosting;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.WebUtilities;
using TournamentManager.Application.Features.Identity;
using Xunit;

namespace TournamentManager.Tests;

public sealed class GoogleFlowTests
{
    [Fact]
    public async Task OAuthRequiresCsrfStateAndVerifiedProviderEmail_WithNoRealGoogleRequests()
    {
        var external = new FakeExternal(); var backchannel = new GoogleBackchannel();
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Authentication:Google:ClientId", "test-client");
            builder.UseSetting("Authentication:Google:ClientSecret", "test-secret");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IExternalAccounts>(); services.AddSingleton<IExternalAccounts>(external);
                services.RemoveAll<IAccountAccess>(); services.AddSingleton<IAccountAccess>(new IdentityEndpointsTests.FakeAccounts());
                services.Configure<GoogleOptions>("Google", options => options.Backchannel = new HttpClient(backchannel));
            });
        });
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/auth/google/start", null)).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(client);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/auth/google/start?link=true", null)).StatusCode);
        var begin = await client.PostAsync("/api/auth/google/start", null);
        Assert.Equal(HttpStatusCode.Redirect, begin.StatusCode);
        var query = QueryHelpers.ParseQuery(begin.Headers.Location!.Query);
        Assert.True(query.ContainsKey("state")); Assert.Equal("S256", query["code_challenge_method"]);
        var forged = await client.GetAsync("/api/auth/google/callback?code=fake&state=forged");
        Assert.Equal(HttpStatusCode.Redirect, forged.StatusCode); Assert.Equal(0, backchannel.Calls);
        var callback = await client.GetAsync("/api/auth/google/callback?code=fake&state=" + Uri.EscapeDataString(query["state"].ToString()));
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal("/api/auth/google/complete", callback.Headers.Location!.ToString());
        var finish = await client.GetAsync(callback.Headers.Location);
        Assert.Equal(HttpStatusCode.Redirect, finish.StatusCode);
        Assert.True(external.Verified); Assert.Equal("google-subject", external.Subject);
        Assert.Contains("account-google-error", finish.Headers.Location!.ToString()); // fake store deliberately rejects login
        Assert.Equal(2, backchannel.Calls);
        await IdentityEndpointsTests.RegisterAndLogin(client, "owner@example.test", "Dueño");
        var linking = await client.PostAsync("/api/auth/google/start?link=true", null);
        var linkState = QueryHelpers.ParseQuery(linking.Headers.Location!.Query)["state"].ToString();
        (await client.PostAsJsonAsync("/api/auth/logout", new { })).EnsureSuccessStatusCode();
        await IdentityEndpointsTests.RegisterAndLogin(client, "other@example.test", "Otra cuenta");
        var changed = await client.GetAsync("/api/auth/google/callback?code=fake&state=" + Uri.EscapeDataString(linkState));
        var rejectedLink = await client.GetAsync(changed.Headers.Location);
        Assert.Contains("account-google-error", rejectedLink.Headers.Location!.ToString());
        Assert.Equal(1, external.Calls); // The account changed during OAuth: never call the linking store.
    }
    private sealed class GoogleBackchannel : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            var token = request.RequestUri!.AbsolutePath.Contains("token");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(token
                ? "{\"access_token\":\"test-access\",\"token_type\":\"Bearer\",\"expires_in\":3600}"
                : "{\"id\":\"google-subject\",\"email\":\"player@example.test\",\"verified_email\":true,\"name\":\"Jugador\"}", System.Text.Encoding.UTF8, "application/json") });
        }
    }
    private sealed class FakeExternal : IExternalAccounts
    {
        public bool Verified { get; private set; }
        public int Calls { get; private set; }
        public string? Subject { get; private set; }
        public Task<AuthenticatedAccount?> GoogleAsync(string subject, string email, bool verified, string? displayName, Guid? linkAccountId, CancellationToken ct)
        { Calls++; Verified = verified; Subject = subject; return Task.FromResult<AuthenticatedAccount?>(null); }
        public Task<AccountMethods?> MethodsAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> UnlinkGoogleAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    }
}
