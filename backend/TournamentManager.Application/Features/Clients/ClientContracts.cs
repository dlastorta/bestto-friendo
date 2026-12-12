using TournamentManager.Application.Features.Identity;
using TournamentManager.Domain.Clients;

namespace TournamentManager.Application.Features.Clients;

public sealed record ClientScope(Guid Id, string Name, string Origin, string ConnectionKey, string? DatabaseName = null)
{
    public const string InitialConnectionKey = "TournamentDb";
    public static ClientScope Initial(string origin) => new(Client.InitialId, "Cliente inicial", origin, InitialConnectionKey);
}
/// <summary>Host route of a non-initial client, as stored by the platform registry.</summary>
public sealed record ClientRoute(string Host, ClientScope Scope);
public sealed class ClientNotSelectedException()
    : InvalidOperationException("No se seleccionó un cliente para esta operación. Toda operación fuera de HTTP debe elegirlo explícitamente.");

/// <summary>
/// Client of the current scope. It starts unselected and fails closed: code that runs without
/// host resolution (jobs, tools, tests) must call <see cref="Select"/> instead of silently
/// falling back to the initial client's database.
/// </summary>
public sealed class CurrentClient
{
    private ClientScope? scope;
    public bool IsSelected => scope is not null;
    public ClientScope Scope => scope ?? throw new ClientNotSelectedException();
    public bool IsInitial => Scope.Id == Client.InitialId;
    public void Select(ClientScope value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (scope is not null && scope.Id != value.Id)
            throw new InvalidOperationException("El cliente de esta operación ya fue seleccionado y no puede cambiarse.");
        scope = value;
    }
}
public interface IPlatformOperator { bool IsAuthorized { get; } }
public interface IClientDirectory
{
    Task<IReadOnlyList<ClientRoute>> ListRoutesAsync(CancellationToken ct);
    Task<IReadOnlyList<Client>> ListAsync(CancellationToken ct);
    Task<Client?> FindAsync(Guid id, CancellationToken ct);
    Task AddAsync(Client client, CancellationToken ct);
    Task SaveAsync(Client client, CancellationToken ct);
}
public sealed record CreateClient(string? Name, string? Origin, string? ConnectionKey);
public sealed record SetFinanceModule(bool Enabled, int ExpectedVersion);
public sealed record ClientView(Guid Id, string Name, string Origin, bool FinanceEnabled, int Version, IReadOnlyCollection<ModuleChange> Changes, bool ThirdTimeEnabled = false);

public sealed class ClientAdministration(IPlatformOperator platform, ICurrentAccount account, IClientDirectory directory, CurrentClient current)
{
    private void Authorize() { if (!platform.IsAuthorized || account.AccountId is null) throw new UnauthorizedAccessException(); }
    private ClientView View(Client c) => new(c.Id, c.Name,
        c.Id == Client.InitialId && current.Scope.Origin.Length > 0 ? current.Scope.Origin : c.Origin,
        c.FinanceEnabled, c.Version, c.Changes, c.ThirdTimeEnabled);
    public async Task<IReadOnlyList<ClientView>> ListAsync(CancellationToken ct)
    { Authorize(); return (await directory.ListAsync(ct)).Select(View).ToArray(); }
    public async Task<ClientView> CreateAsync(CreateClient command, CancellationToken ct)
    {
        Authorize();
        var client = Client.Create(command.Name, command.Origin, command.ConnectionKey);
        await directory.AddAsync(client, ct);
        return View(client);
    }
    public async Task<ClientView?> SetFinanceAsync(Guid id, SetFinanceModule command, CancellationToken ct)
    {
        Authorize();
        var client = await directory.FindAsync(id, ct);
        if (client is null) return null;
        client.SetFinance(command.Enabled, command.ExpectedVersion, account.AccountId!.Value, DateTimeOffset.UtcNow);
        await directory.SaveAsync(client, ct);
        return View(client);
    }
    public async Task<ClientView?> SetThirdTimeAsync(Guid id, SetThirdTimeModule command, CancellationToken ct)
    {
        Authorize();
        var client = await directory.FindAsync(id, ct);
        if (client is null) return null;
        client.SetThirdTime(command.Enabled, command.ExpectedVersion, account.AccountId!.Value, DateTimeOffset.UtcNow);
        await directory.SaveAsync(client, ct);
        return View(client);
    }
}
public sealed record SetThirdTimeModule(bool Enabled, int ExpectedVersion);
