using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Identity;
using Xunit;

namespace TournamentManager.Tests;

public sealed class ResendAccountEmailTests
{
    private sealed class Mailbox(HttpStatusCode status) : HttpMessageHandler
    {
        public int Requests { get; private set; }
        public string? Payload { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests++;
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://api.resend.com/emails", request.RequestUri?.AbsoluteUri);
            Assert.Equal("Bearer test-key", request.Headers.Authorization?.ToString());
            Payload = await request.Content!.ReadAsStringAsync(ct);
            return new(status) { Content = new StringContent("private-response") };
        }
    }

    private static WebApplicationFactory<Program> Factory(Mailbox mailbox,
        string invited = "owner@example.test", string key = "test-key") =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Accounts:EmailProvider", "Resend");
            builder.UseSetting("Deployment:InvitedEmail", invited);
            builder.UseSetting("Accounts:Resend:ApiKey", key);
            builder.ConfigureTestServices(services => services.AddHttpClient("AccountResend")
                .ConfigurePrimaryHttpMessageHandler(() => mailbox));
        });

    [Fact]
    public async Task VerifiedDomainUsesOnlyExactInvitations()
    {
        using var mailbox = new Mailbox(HttpStatusCode.OK);
        using var factory = Factory(mailbox).WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Accounts:PublicBaseUrl", "https://besttofriendo.com");
            builder.UseSetting("Deployment:InvitedOrganizers", "first@example.test, second@example.test");
        });
        using var scope = factory.Services.CreateScope();
        var email = scope.ServiceProvider.GetRequiredService<IAccountEmail>();
        await email.SendAsync("SECOND@example.test", "Test", "Test", default);
        using var json = JsonDocument.Parse(mailbox.Payload!);
        Assert.Equal("Bestto Friendo <noreply@besttofriendo.com>", json.RootElement.GetProperty("from").GetString());
        Assert.Equal("second@example.test", Assert.Single(json.RootElement.GetProperty("to").EnumerateArray()).GetString());
        await Assert.ThrowsAsync<InvalidOperationException>(() => email.SendAsync("second@example.test.invalid", "Test", "Test", default));
        Assert.Equal(1, mailbox.Requests);
    }

    [Theory]
    [InlineData("Verificar tu email", "confirm")]
    [InlineData("Recuperar tu cuenta", "reset")]
    public async Task SendsOnlyToConfiguredAddress(string subject, string action)
    {
        using var mailbox = new Mailbox(HttpStatusCode.OK);
        using var factory = Factory(mailbox);
        using var scope = factory.Services.CreateScope();
        var link = $"https://site.example.test/#account-{action}?token=example";
        await scope.ServiceProvider.GetRequiredService<IAccountEmail>()
            .SendAsync("OWNER@example.test", subject, link, default);
        Assert.Equal(1, mailbox.Requests);
        using var json = JsonDocument.Parse(mailbox.Payload!);
        var root = json.RootElement;
        Assert.Equal("owner@example.test", Assert.Single(root.GetProperty("to").EnumerateArray()).GetString());
        Assert.Equal("Bestto Friendo <onboarding@resend.dev>", root.GetProperty("from").GetString());
        Assert.Equal(subject, root.GetProperty("subject").GetString());
        Assert.Equal(link, root.GetProperty("text").GetString());
        Assert.DoesNotContain("test-key", mailbox.Payload);
    }

    [Theory]
    [InlineData("", "test-key")]
    [InlineData("owner@example.test", "")]
    [InlineData("other@example.test", "test-key")]
    public async Task InvalidConfigurationOrRecipientNeverSends(string invited, string key)
    {
        using var mailbox = new Mailbox(HttpStatusCode.OK);
        using var factory = Factory(mailbox, invited, key);
        using var scope = factory.Services.CreateScope();
        await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider
            .GetRequiredService<IAccountEmail>().SendAsync("owner@example.test", "Test", "Test", default));
        Assert.Equal(0, mailbox.Requests);
    }

    [Fact]
    public async Task ProviderFailureDoesNotExposePayloadOrRetry()
    {
        using var mailbox = new Mailbox(HttpStatusCode.TooManyRequests);
        using var factory = Factory(mailbox);
        using var scope = factory.Services.CreateScope();
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => scope.ServiceProvider
            .GetRequiredService<IAccountEmail>().SendAsync("owner@example.test", "Test", "private-link", default));
        Assert.Equal(HttpStatusCode.TooManyRequests, ex.StatusCode);
        Assert.DoesNotContain("private", ex.Message);
        Assert.Equal(1, mailbox.Requests);
    }
}
