using System.Data;
using Microsoft.EntityFrameworkCore;
using TournamentManager.Application.Features.Games;
using TournamentManager.Domain.Tournaments;
using TournamentManager.Infrastructure.Persistence;

namespace TournamentManager.Infrastructure.Games;

internal sealed class EfMetagameSource(TournamentDbContext db) : IMetagameSource
{
    public async Task<IReadOnlyList<MetagameTournamentData>> ReadAsync(Guid gameId, Guid? tournamentId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var tournaments = await db.Tournaments.AsNoTracking().Include(t => t.StartedRules)
            .Where(t => t.GameId == gameId && t.Status == TournamentStatus.Finished && t.PublishedAt != null &&
                (tournamentId == null || t.Id == tournamentId)).OrderByDescending(t => t.FinishedAt).ToArrayAsync(ct);
        var report = new List<MetagameTournamentData>();
        foreach (var tournament in tournaments)
        {
            var total = await db.Registrations.CountAsync(r => r.TournamentId == tournament.Id, ct);
            // Project only consenting historical metadata. No deck text, source references or private classifications.
            var participants = await (from r in db.Registrations.AsNoTracking()
                join s in db.Set<TournamentDeckSnapshot>().AsNoTracking() on r.Id equals s.RegistrationId
                where r.TournamentId == tournament.Id && r.PublicSnapshotNumber == s.Number
                select new ClassifiedParticipant(r.PlayerId, s.FormatId, s.FormatName, s.ArchetypeId, s.ArchetypeName)).ToArrayAsync(ct);
            var matches = await db.Matches.AsNoTracking().Include(m => m.Results).Where(m => m.TournamentId == tournament.Id).ToArrayAsync(ct);
            report.Add(new(tournament.Id, tournament.Name, tournament.StartedRules!, total, participants, matches));
        }
        await tx.CommitAsync(ct);
        return report;
    }
}
