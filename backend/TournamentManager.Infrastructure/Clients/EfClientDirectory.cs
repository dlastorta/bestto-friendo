using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Npgsql;
using TournamentManager.Application.Features.Clients;
using TournamentManager.Domain.Clients;
using TournamentManager.Infrastructure.Persistence;

namespace TournamentManager.Infrastructure.Clients;

internal sealed class EfClientDirectory : IClientDirectory, IDisposable
{
    private readonly TournamentDbContext registry;
    private readonly IConfiguration config;
    private readonly IHostEnvironment environment;
    public EfClientDirectory(IConfiguration config, IHostEnvironment environment)
    {
        this.config = config; this.environment = environment;
        // Always use the platform connection, never the client selected by the incoming request.
        registry = new(new DbContextOptionsBuilder<TournamentDbContext>()
            .UseNpgsql(config.GetConnectionString("TournamentDb")).Options);
    }
    public async Task<IReadOnlyList<ClientRoute>> ListRoutesAsync(CancellationToken ct) =>
        (await registry.Set<Client>().AsNoTracking().Where(c => c.Id != Client.InitialId)
            .Select(c => new { c.Host, c.Id, c.Name, c.Origin, c.ConnectionKey, c.DatabaseName }).ToListAsync(ct))
        .Select(c => new ClientRoute(c.Host, new(c.Id, c.Name, c.Origin, c.ConnectionKey, c.DatabaseName))).ToArray();
    public async Task<IReadOnlyList<Client>> ListAsync(CancellationToken ct) =>
        await registry.Set<Client>().AsNoTracking().Include(c => c.Changes).OrderBy(c => c.Name).ToListAsync(ct);
    public Task<Client?> FindAsync(Guid id, CancellationToken ct) =>
        registry.Set<Client>().Include(c => c.Changes).SingleOrDefaultAsync(c => c.Id == id, ct);

    public async Task AddAsync(Client client, CancellationToken ct)
    {
        var origin = new Uri(client.Origin);
        if (origin.Scheme != "https" && !(environment.IsDevelopment() &&
            (origin.IsLoopback || origin.Host.EndsWith(".localhost", StringComparison.Ordinal))))
            throw new ClientRuleException("El cliente requiere HTTPS fuera de loopback Development.");
        var initial = new Uri(config["Accounts:PublicBaseUrl"] ?? "http://localhost:5173");
        if (client.Host == initial.IdnHost || client.Host is "localhost" or "127.0.0.1" or "::1")
            throw new ClientRuleException("Ese host está reservado para el cliente inicial.");
        if (!client.ConnectionKey.StartsWith("Client_", StringComparison.Ordinal) ||
            config.GetConnectionString(client.ConnectionKey) is not { Length: > 0 } connection)
            throw new ClientRuleException("El operador debe configurar primero una conexión Client_* dedicada.");
        var target = new NpgsqlConnectionStringBuilder(connection);
        client.AssignDatabase(target.Database ?? "");
        foreach (var key in (await registry.Set<Client>().Select(c => c.ConnectionKey).ToListAsync(ct)).Append("TournamentDb"))
        {
            if (config.GetConnectionString(key) is not { Length: > 0 } existing) continue;
            var other = new NpgsqlConnectionStringBuilder(existing);
            if (string.Equals(target.Database, other.Database, StringComparison.OrdinalIgnoreCase))
                throw new ClientRuleException("Cada cliente debe usar una base con nombre independiente.");
        }
        // Provisioning is operational: never create an un-migrated tenant or copy another client's data.
        await using var candidate = new TournamentDbContext(new DbContextOptionsBuilder<TournamentDbContext>().UseNpgsql(connection).Options);
        if ((await candidate.Database.GetPendingMigrationsAsync(ct)).Any())
            throw new ClientRuleException("La base del cliente requiere aplicar sus migraciones antes del alta.");
        if (await candidate.Users.AnyAsync(ct) || await candidate.Tournaments.AnyAsync(ct) || await candidate.Games.AnyAsync(ct))
            throw new ClientRuleException("El alta requiere una base vacía de cuentas, juegos y torneos.");
        registry.Add(client);
        await SaveAsync(client, ct);
    }
    public async Task SaveAsync(Client client, CancellationToken ct)
    {
        try { await registry.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ClientConflictException("La configuración cambió. Recargá."); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { throw new ClientConflictException("El host o conexión ya está asignado a un cliente."); }
    }
    public void Dispose() => registry.Dispose();
}
