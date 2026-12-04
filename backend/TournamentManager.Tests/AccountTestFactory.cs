using System.Collections.Concurrent;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TournamentManager.Application.Features.Identity;

namespace TournamentManager.Tests;

internal sealed class TestMailbox : IAccountEmail
{
    public ConcurrentQueue<(string Email, string Body)> Messages { get; } = new();
    public Task SendAsync(string email, string subject, string body, CancellationToken ct)
    { Messages.Enqueue((email, body)); return Task.CompletedTask; }
}

internal static class AccountTestFactory
{
    public static WebApplicationFactory<Program> Create(TestMailbox? mailbox = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAccountEmail>();
            services.AddSingleton<IAccountEmail>(mailbox ?? new TestMailbox());
        }));
}
