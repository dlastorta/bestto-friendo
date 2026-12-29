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
    private readonly SemaphoreSlim delivered = new(0);
    public async Task WaitForCountAsync(int count)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (Messages.Count < count) await delivered.WaitAsync(timeout.Token);
    }
    public Task SendAsync(string email, string subject, string body, CancellationToken ct)
    { Messages.Enqueue((email, body)); delivered.Release(); return Task.CompletedTask; }
}

internal static class AccountTestFactory
{
    public static WebApplicationFactory<Program> Create(TestMailbox? mailbox = null, int? seedEmailBudget = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAccountEmail>();
            services.AddSingleton<IAccountEmail>(mailbox ?? new TestMailbox());
            // Large tournament fixtures register several fictional players on the same test IP.
            // Only these fixtures raise the email budget; production defaults are tested separately.
            if (seedEmailBudget is { } budget)
                services.Configure<TournamentManager.Api.Features.System.AbuseProtectionOptions>(o => o.EmailsPerMinute = budget);
        }));
}
