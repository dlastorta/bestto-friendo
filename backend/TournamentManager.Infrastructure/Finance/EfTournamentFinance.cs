using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using TournamentManager.Application.Features.Clients;
using TournamentManager.Application.Features.Finance;
using TournamentManager.Domain.Clients;
using TournamentManager.Domain.Finance;
using TournamentManager.Infrastructure.Persistence;

namespace TournamentManager.Infrastructure.Finance;

internal sealed class EfTournamentFinance(TournamentDbContext db) : ITournamentFinance
{
    public Task<TournamentLedger?> FindAsync(Guid tournamentId, CancellationToken ct) =>
        db.Set<TournamentLedger>().Include(l => l.Entries).Include(l => l.Budgets).ThenInclude(b => b.Lines)
            .AsSingleQuery().SingleOrDefaultAsync(l => l.TournamentId == tournamentId, ct);
    public async Task SaveAsync(TournamentLedger ledger, bool isNew, CancellationToken ct)
    {
        if (isNew) db.Add(ledger);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new FinanceConflictException("La cuenta del torneo cambió. Recargá."); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { throw new FinanceConflictException("La operación ya fue registrada o cambió la cuenta. Recargá."); }
    }
}

internal sealed class ClientModuleAccess(IConfiguration config, CurrentClient current) : IClientModuleAccess
{
    private TournamentDbContext OpenRegistry() => new(new DbContextOptionsBuilder<TournamentDbContext>()
        .UseNpgsql(config.GetConnectionString("TournamentDb")).Options);
    public async Task<bool> FinanceEnabledAsync(CancellationToken ct)
    {
        await using var db = OpenRegistry();
        return await db.Set<Client>().AnyAsync(c => c.Id == current.Scope.Id && c.FinanceEnabled, ct);
    }
    public async Task<IAsyncDisposable> AcquireFinanceWriteAsync(CancellationToken ct)
    {
        var db = OpenRegistry();
        try
        {
            await db.Database.BeginTransactionAsync(ct);
            // Disabling the module waits for existing financial commits; subsequent writes see disabled.
            var client = await db.Set<Client>().FromSqlInterpolated(
                $"SELECT * FROM platform_clients WHERE \"Id\" = {current.Scope.Id} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
            if (client is null || !client.FinanceEnabled) throw new FinanceReadOnlyException();
            return db; // Disposing rolls back the read-only transaction and releases its row lock.
        }
        catch { await db.DisposeAsync(); throw; }
    }
}
