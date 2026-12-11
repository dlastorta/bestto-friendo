using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Clients;

namespace TournamentManager.Tests;

/// <summary>
/// Scopes created outside HTTP have no client until one is chosen explicitly (fail-closed).
/// Test fixtures that seed or inspect the initial client's database select it here.
/// </summary>
internal static class ClientScopeTestSupport
{
    public static IServiceScope CreateInitialClientScope(this IServiceProvider services)
    {
        var scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<CurrentClient>().Select(ClientScope.Initial("http://localhost:5173"));
        return scope;
    }
}
