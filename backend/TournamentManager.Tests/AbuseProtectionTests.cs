using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TournamentManager.Api.Features.System;
using Xunit;

namespace TournamentManager.Tests;

public sealed class AbuseProtectionTests
{
    private static WebApplicationFactory<Program> Factory(Action<AbuseProtectionOptions> configure) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.Configure(configure);
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = "load-test";
                options.DefaultChallengeScheme = "load-test";
            }).AddScheme<AuthenticationSchemeOptions, LoadTestAuthentication>("load-test", _ => { });
        }));

    [Fact]
    public async Task AccountsSharingAnIpHaveIndependentBudgets()
    {
        using var factory = Factory(o => o.UserRequestsPerMinute = 2);
        using var first = factory.CreateClient();
        using var second = factory.CreateClient();
        first.DefaultRequestHeaders.Add("Test-Account", "one");
        second.DefaultRequestHeaders.Add("Test-Account", "two");
        for (var i = 0; i < 2; i++) (await first.GetAsync("/api/auth/csrf")).EnsureSuccessStatusCode();
        var rejected = await first.GetAsync("/api/auth/csrf");
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.NotNull(rejected.Headers.RetryAfter);
        Assert.True(rejected.Headers.CacheControl?.NoStore);
        (await second.GetAsync("/api/auth/csrf")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task ForgedForwardingHeadersDoNotResetAnonymousBudget()
    {
        using var factory = Factory(o => o.AnonymousRequestsPerMinute = 1);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Pages-Client-IP", "203.0.113.1");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.1");
        (await client.GetAsync("/api/auth/csrf")).EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Remove("X-Pages-Client-IP");
        client.DefaultRequestHeaders.Add("X-Pages-Client-IP", "203.0.113.2");
        client.DefaultRequestHeaders.Remove("X-Forwarded-For");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.2");
        client.DefaultRequestHeaders.Add("CF-Connecting-IP", "203.0.113.3");
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/auth/csrf")).StatusCode);
    }

    [Fact]
    public async Task GlobalBudgetCannotBeResetByChangingAccounts()
    {
        using var factory = Factory(o => o.RequestsPerMinute = 1);
        using var client = factory.CreateClient();
        (await client.GetAsync("/api/health/live")).EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Add("Test-Account", "new-account");
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/auth/csrf")).StatusCode);
    }

    [Fact]
    public async Task WriteBudgetDoesNotBlockReadsOrRemoveCsrfValidation()
    {
        using var factory = Factory(o => o.WritesPerMinute = 1);
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/auth/login", Json())).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsync("/api/auth/login", Json())).StatusCode);
        (await client.GetAsync("/api/auth/csrf")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task EmailBudgetIsSharedAcrossRegistrationConfirmationAndRecovery()
    {
        using var factory = Factory(o => o.EmailsPerMinute = 2);
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/auth/register", Json())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/auth/confirmation", Json())).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsync("/api/auth/recovery", Json())).StatusCode);
    }

    [Fact]
    public async Task GenerationAndRegenerationShareExpensiveBudgetAndStillRequireAuthorization()
    {
        using var factory = Factory(o => o.ExpensiveRequestsPerMinute = 1);
        using var client = factory.CreateClient();
        var path = "/api/tournaments/" + Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync(path + "/rounds", Json())).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsync(path + "/rounds/regenerate", Json())).StatusCode);
        (await client.GetAsync("/api/auth/csrf")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task OversizedBodyIsRejectedBeforeEndpointExecution()
    {
        using var factory = Factory(o => o.MaxRequestBodyBytes = 32);
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge,
            (await client.PostAsync("/api/auth/login", new StringContent(new string('x', 33)))).StatusCode);
    }

    [Fact]
    public async Task ConcurrentBudgetRejectsWithoutQueueAndReleasesAfterFailure()
    {
        using var factory = Factory(_ => { });
        using var admission = new RequestAdmission(Options.Create(new AbuseProtectionOptions { ConcurrentRequests = 1 }));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        DefaultHttpContext Context() => new() { RequestServices = factory.Services, Response = { Body = new MemoryStream() } };
        var first = admission.InvokeAsync(Context(), async _ => { entered.SetResult(); await release.Task; throw new InvalidOperationException(); });
        await entered.Task;
        var second = Context();
        try
        {
            await admission.InvokeAsync(second, _ => throw new Exception("Must not execute"));
            Assert.Equal(429, second.Response.StatusCode);
        }
        finally { release.SetResult(); }
        await Assert.ThrowsAsync<InvalidOperationException>(() => first);
        var called = false;
        await admission.InvokeAsync(Context(), _ => { called = true; return Task.CompletedTask; });
        Assert.True(called);
    }

    private static StringContent Json() => new("{}", System.Text.Encoding.UTF8, "application/json");

    [Fact]
    public async Task OnlyReceiptUploadsAllowLargerBodiesAndStillRequireAuthentication()
    {
        using var factory = Factory(_ => { });
        using var client = factory.CreateClient();
        var path = $"/api/tournaments/{Guid.NewGuid()}/finance/entries/{Guid.NewGuid()}/receipts";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync(path, new ByteArrayContent(new byte[2 * 1024 * 1024]))).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await client.PostAsync(path,
            new ByteArrayContent(new byte[TournamentManager.Application.Features.Finance.ReceiptUpload.MaxBytes + 1]))).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await client.PostAsync("/api/auth/login", new ByteArrayContent(new byte[2 * 1024 * 1024]))).StatusCode);
    }

    [Theory]
    [InlineData("192.0.2.10", "203.0.113.1", "https")]
    [InlineData("192.0.2.11", "192.0.2.11", "http")]
    public async Task OnlyExplicitlyTrustedProxyCanForwardClientAddress(string remote, string expectedIp, string expectedScheme)
    {
        using var factory = Factory(_ => { }).WithWebHostBuilder(builder =>
            builder.UseSetting("ReverseProxy:KnownProxies:0", "192.0.2.10"));
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(remote);
        context.Request.Scheme = "http";
        context.Request.Headers["X-Forwarded-For"] = "203.0.113.1";
        context.Request.Headers["X-Forwarded-Proto"] = "https";
        var middleware = new ForwardedHeadersMiddleware(_ => Task.CompletedTask,
            factory.Services.GetRequiredService<ILoggerFactory>(),
            factory.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>());
        await middleware.Invoke(context);
        Assert.Equal(expectedIp, context.Connection.RemoteIpAddress?.ToString());
        Assert.Equal(expectedScheme, context.Request.Scheme);
    }
}

internal sealed class LoadTestAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var id = Request.Headers["Test-Account"].FirstOrDefault();
        return Task.FromResult(id is null ? AuthenticateResult.NoResult() : AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id)], Scheme.Name)), Scheme.Name)));
    }
}
