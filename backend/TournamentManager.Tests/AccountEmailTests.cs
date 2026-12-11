using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Identity;
using Xunit;

namespace TournamentManager.Tests;

public sealed class AccountEmailTests
{
    [Fact]
    public async Task SmtpDeliversToControlledLocalMailboxWithoutExternalServices()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var receive = Task.Run(async () =>
        {
            using var socket = await listener.AcceptTcpClientAsync(timeout.Token);
            await using var stream = socket.GetStream();
            using var reader = new StreamReader(stream);
            await using var writer = new StreamWriter(stream) { AutoFlush = true, NewLine = "\r\n" };
            await writer.WriteLineAsync("220 local.test SMTP");
            var data = false; var lines = new List<string>();
            while (await reader.ReadLineAsync(timeout.Token) is { } line)
            {
                if (data)
                {
                    if (line == ".") { data = false; await writer.WriteLineAsync("250 accepted"); }
                    else lines.Add(line);
                }
                else if (line.StartsWith("DATA")) { data = true; await writer.WriteLineAsync("354 send data"); }
                else if (line.StartsWith("QUIT")) { await writer.WriteLineAsync("221 bye"); break; }
                else await writer.WriteLineAsync("250 OK");
            }
            return string.Join('\n', lines);
        }, timeout.Token);
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            { ["Accounts:Smtp:Host"] = "127.0.0.1", ["Accounts:Smtp:Port"] = port.ToString(), ["Accounts:Smtp:StartTls"] = "false" })));
        using var scope = factory.Services.CreateInitialClientScope();
        await scope.ServiceProvider.GetRequiredService<IAccountEmail>().SendAsync("recipient@example.test", "Verification test", "Controlled mailbox body", timeout.Token);
        var received = await receive;
        Assert.Contains("recipient@example.test", received); Assert.Contains("Controlled mailbox body", received);
    }

    [Fact]
    public async Task ProductionRejectsCleartextSmtp()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            { ["Accounts:Smtp:StartTls"] = "false" }));
        });
        using var scope = factory.Services.CreateInitialClientScope();
        await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<IAccountEmail>()
            .SendAsync("recipient@example.test", "Test", "Test", default));
    }
}
