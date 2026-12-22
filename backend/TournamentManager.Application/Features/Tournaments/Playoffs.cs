using System.Security.Cryptography;
using TournamentManager.Application.Features.Identity;
using TournamentManager.Domain.Tournaments;

namespace TournamentManager.Application.Features.Tournaments;

public sealed record PlayoffCommand(int? ExpectedLifecycleVersion, int? ExpectedMatchesVersion, int? ExpectedResultsVersion,
    string? Reason = null, string? Outcome = null, string? Kind = null, int? ExpectedVersion = null);
public sealed record PlayoffResultDto(int Number, string Outcome, string Kind, string Reason, Guid ActorPlayerId, DateTimeOffset RecordedAt);
public sealed record PlayoffMatchDto(Guid Id, int Stage, int Slot, Guid PlayerOneId, Guid PlayerTwoId, int Version,
    Guid? WinnerId, IReadOnlyList<PlayoffResultDto> Results);
public sealed record PlayoffDto(Guid Id, int Revision, int AlgorithmVersion, int SourceMatchesVersion, int SourceResultsVersion,
    Guid ActorPlayerId, DateTimeOffset CreatedAt, string Reason, DateTimeOffset? StartedAt, Guid? StartedByPlayerId,
    IReadOnlyList<Guid> SeedOrder, IReadOnlyList<int> SourcePositions, Guid? ChampionId, IReadOnlyList<PlayoffMatchDto> Matches);
public sealed record PlayoffView(TournamentDto Tournament, IReadOnlyList<ParticipantStatus> Participants, IReadOnlyList<PlayoffDto> Brackets, string? GenerationBlocker = null);
public sealed record PublicPlayoffMatch(int Stage, int Slot, Guid PlayerOneId, Guid PlayerTwoId, Guid? WinnerId, string? Kind);
public sealed record PublicPlayoff(IReadOnlyList<Guid> Seeds, Guid? ChampionId, IReadOnlyList<PublicPlayoffMatch> Matches);

public sealed class PlayoffsHandler(ICurrentAccount current, IPlayerProfiles profiles, ITournamentDrafts tournaments,
    ITournamentRegistrations registrations, ITournamentMatches matches, ITournamentByes byes)
{
    private async Task<Tournament?> OwnedAsync(Guid id, CancellationToken ct)
    {
        var account = current.AccountId ?? throw new UnauthorizedAccessException();
        if (!current.CanOrganizeTournaments) throw new TournamentAccessDeniedException();
        var player = await profiles.FindByAccountAsync(account, ct) ?? throw new UnauthorizedAccessException();
        return await tournaments.FindOwnedAsync(id, player.Id, ct);
    }

    public async Task<PlayoffView?> GetAsync(Guid id, CancellationToken ct)
    {
        var t = await OwnedAsync(id, ct);
        return t is null ? null : await ViewAsync(t, ct);
    }

    public async Task<PlayoffView?> ExecuteAsync(Guid id, string action, PlayoffCommand command, Guid? matchId, CancellationToken ct)
    {
        var t = await OwnedAsync(id, ct);
        if (t is null) return null;
        if (command.ExpectedLifecycleVersion is not { } lifecycle || command.ExpectedMatchesVersion is not { } assignments ||
            command.ExpectedResultsVersion is not { } results)
            throw new TournamentRuleViolationException("Indicá las versiones esperadas del torneo y sus resultados.");
        var now = DateTimeOffset.UtcNow;
        switch (action)
        {
            case "generate":
                var players = (await registrations.ListParticipantsAsync(id, ct)).Select(p => p.PlayerId).ToArray();
                var draw = players.ToArray();
                RandomNumberGenerator.Shuffle(draw.AsSpan());
                t.GeneratePlayoff(players, (await matches.ListAsync(id, ct)).ToArray(), (await byes.ListAsync(id, ct)).ToArray(),
                    draw, command.Reason, lifecycle, assignments, results, t.OrganizerPlayerId, now);
                break;
            case "start": t.StartPlayoff(lifecycle, assignments, results, t.OrganizerPlayerId, now); break;
            case "advance": t.AdvancePlayoff(lifecycle, assignments, results, t.OrganizerPlayerId, now); break;
            case "result":
                if (matchId is null || command.ExpectedVersion is null)
                    throw new TournamentRuleViolationException("Indicá la partida y versión del resultado.");
                t.RecordPlayoffResult(matchId.Value, command.Outcome, command.Kind, command.Reason, command.ExpectedVersion.Value,
                    lifecycle, assignments, results, t.OrganizerPlayerId, now);
                break;
            default: throw new TournamentRuleViolationException("Operación desconocida.");
        }
        await tournaments.SaveAsync(t, ct);
        return await ViewAsync(t, ct);
    }

    private async Task<PlayoffView> ViewAsync(Tournament t, CancellationToken ct)
    {
        var participants = await registrations.ListParticipantsAsync(t.Id, ct);
        string? blocker = null;
        if (t.Status == TournamentStatus.InProgress && t.CurrentPlayoff?.StartedAt is null)
        {
            try
            {
                var games = await matches.ListAsync(t.Id, ct);
                t.EnsurePlayoffEligible(participants.Count, games);
                RoundProgress.EnsureComplete(participants.Select(p => p.PlayerId).ToArray(), games, await byes.ListAsync(t.Id, ct), t);
            }
            catch (TournamentConflictException ex) { blocker = ex.Message; }
            catch (TournamentRuleViolationException ex) { blocker = ex.Message; }
        }
        return new(TournamentDraftsHandler.ToDto(t), participants, t.Playoffs.OrderByDescending(b => b.Revision).Select(b => new PlayoffDto(
            b.Id, b.Revision, b.AlgorithmVersion, b.SourceMatchesVersion, b.SourceResultsVersion, b.ActorPlayerId, b.CreatedAt,
            b.Reason, b.StartedAt, b.StartedByPlayerId, b.SeedOrder, b.SourcePositions, b.ChampionId,
            b.Matches.OrderBy(m => m.Stage).ThenBy(m => m.Slot).Select(m => new PlayoffMatchDto(m.Id, m.Stage, m.Slot,
                m.PlayerOneId, m.PlayerTwoId, m.Version, m.WinnerId, m.Results.OrderBy(r => r.Number).Select(r =>
                    new PlayoffResultDto(r.Number, r.Outcome, r.Kind, r.Reason, r.ActorPlayerId, r.RecordedAt)).ToArray())).ToArray())).ToArray(), blocker);
    }

    internal static PublicPlayoff? ToPublic(PlayoffBracket? b) => b is null ? null : new(b.SeedOrder.Take(8).ToArray(), b.ChampionId,
        b.Matches.OrderBy(m => m.Stage).ThenBy(m => m.Slot).Select(m => new PublicPlayoffMatch(m.Stage, m.Slot,
            m.PlayerOneId, m.PlayerTwoId, m.WinnerId, m.CurrentResult?.Kind)).ToArray());
}
