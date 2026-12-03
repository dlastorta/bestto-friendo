using Microsoft.EntityFrameworkCore;
using Npgsql;
using TournamentManager.Application.Features.Games;
using TournamentManager.Domain.Games;
using TournamentManager.Infrastructure.Persistence;

namespace TournamentManager.Infrastructure.Games;

internal sealed class EfGameTaxonomy(TournamentDbContext db) : IGameTaxonomy
{
    public async Task<TaxonomyDto> ListAsync(Guid gameId, CancellationToken ct) => new(
        await db.Set<GameFormat>().AsNoTracking().Where(x => x.GameId == gameId).OrderBy(x => x.Name).ToArrayAsync(ct),
        await db.Set<GameArchetype>().AsNoTracking().Where(x => x.GameId == gameId).OrderBy(x => x.Name).ToArrayAsync(ct));
    public Task<GameFormat?> FindFormatAsync(Guid id, CancellationToken ct) => db.Set<GameFormat>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<GameArchetype?> FindArchetypeAsync(Guid id, CancellationToken ct) => db.Set<GameArchetype>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
    public async Task AddFormatAsync(GameFormat format, CancellationToken ct) { db.Add(format); await Save(ct); }
    public async Task AddArchetypeAsync(GameArchetype archetype, CancellationToken ct) { db.Add(archetype); await Save(ct); }
    private async Task Save(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { throw new TaxonomyConflictException(); }
    }
}
