using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using TournamentManager.Application.Features.Clients;
using TournamentManager.Application.Features.ThirdTime;
using TournamentManager.Domain.Clients;
using TournamentManager.Domain.ThirdTime;
using TournamentManager.Infrastructure.Persistence;

namespace TournamentManager.Infrastructure.ThirdTime;

internal sealed class EfThirdTime(TournamentDbContext db) : IThirdTimeStore
{
    public Task<ThirdTimeEvent?> FindAsync(Guid id, CancellationToken ct) => db.Set<ThirdTimeEvent>()
        .Include(e => e.Revisions).SingleOrDefaultAsync(e => e.TournamentId == id, ct);
    public async Task SaveAsync(ThirdTimeEvent value, bool isNew, CancellationToken ct)
    {
        if (isNew) db.Add(value);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ThirdTimeConflictException(); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { throw new ThirdTimeConflictException(); }
    }
}
internal sealed class ThirdTimeModuleAccess(IConfiguration config, CurrentClient current) : IThirdTimeModuleAccess
{
    private TournamentDbContext OpenRegistry() => new(new DbContextOptionsBuilder<TournamentDbContext>()
        .UseNpgsql(config.GetConnectionString("TournamentDb")).Options);
    public async Task<bool> EnabledAsync(CancellationToken ct)
    {
        await using var db = OpenRegistry();
        return await db.Set<Client>().AnyAsync(c => c.Id == current.Scope.Id && c.ThirdTimeEnabled, ct);
    }
    public async Task<IAsyncDisposable> AcquireWriteAsync(CancellationToken ct)
    {
        var db = OpenRegistry();
        try
        {
            await db.Database.BeginTransactionAsync(ct);
            var client = await db.Set<Client>().FromSqlInterpolated(
                $"SELECT * FROM platform_clients WHERE \"Id\" = {current.Scope.Id} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
            if (client is null || !client.ThirdTimeEnabled) throw new ThirdTimeReadOnlyException();
            return db;
        }
        catch { await db.DisposeAsync(); throw; }
    }
}
