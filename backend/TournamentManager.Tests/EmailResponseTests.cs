using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Identity;
using Xunit;

namespace TournamentManager.Tests;

public sealed class EmailResponseTests
{
    [Theory]
    [InlineData("confirmation")]
    [InlineData("recovery")]
    public async Task RespondsBeforeLookingUpAnAddress(string action)
    {
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var original = AccountTestFactory.Create();
        using var factory = original.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddScoped<IAccountRecovery>(p => new Probe(p.GetRequiredService<IHttpContextAccessor>().HttpContext!, started))));
        using var client = factory.CreateClient();
        await IdentityTestSupport.SetCsrfAsync(client);
        var result = await client.PostAsJsonAsync("/api/auth/" + action, new EmailRequest("guest@example.test"));
        Assert.Equal(HttpStatusCode.NoContent, result.StatusCode);
        Assert.True(await started.Task.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    private sealed class Probe(HttpContext context, TaskCompletionSource<bool> started) : IAccountRecovery
    {
        public Task RequestAsync(string? email, bool reset, CancellationToken ct)
        {
            started.SetResult(context.Response.HasStarted);
            return Task.CompletedTask;
        }
        public Task<bool> ActivateAsync(ResetAccountPassword command, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> ConfirmAsync(string? email, string? token, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> ResetAsync(string? email, string? token, string? password, CancellationToken ct) => throw new NotSupportedException();
    }
}
