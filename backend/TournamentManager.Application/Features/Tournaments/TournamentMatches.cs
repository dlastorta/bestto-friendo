using TournamentManager.Application.Features.Identity;
using TournamentManager.Domain.Tournaments;

namespace TournamentManager.Application.Features.Tournaments;

public sealed record CreateMatch(int Round, Guid PlayerOneId, Guid PlayerTwoId);
public sealed record RecordMatchResult(string? Outcome, string? Kind, string? Reason, int? ExpectedVersion,
    Guid[]? WithdrawPlayerIds = null, int? ExpectedMatchesVersion = null);
public sealed record MatchResultDto(int Number, string Outcome, string Kind, string Reason, Guid ActorPlayerId,
    DateTimeOffset RecordedAt, decimal PlayerOnePoints, decimal PlayerTwoPoints);
public sealed record MatchDto(Guid Id, int Round, Guid PlayerOneId, Guid PlayerTwoId, int Version,
    MatchResultDto? Result, IReadOnlyList<MatchResultDto>? History = null, int RoundRevision = 1, bool IsSuperseded = false,
    int? GeneratedRound = null, string? AdvanceError = null, string? NextAction = null,
    int MatchesVersion = 0, int? OneWithdrawalRound = null, int? TwoWithdrawalRound = null);

public interface ITournamentMatches
{
    Task<IReadOnlyList<TournamentMatch>> ListAsync(Guid tournamentId, CancellationToken ct);
    Task<TournamentMatch?> FindAsync(Guid tournamentId, Guid matchId, CancellationToken ct);
    Task AddAsync(TournamentMatch match, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}

public sealed class TournamentMatchesHandler(ICurrentAccount current, IPlayerProfiles profiles,
    ITournamentDrafts tournaments, ITournamentRegistrations registrations, ITournamentMatches matches, ITournamentByes byes, SwissRoundsHandler swiss)
{
    private async Task<Tournament?> OwnedAsync(Guid id, CancellationToken ct)
    {
        var account = current.AccountId ?? throw new UnauthorizedAccessException();
        if (!current.CanOrganizeTournaments) throw new TournamentAccessDeniedException();
        var player = await profiles.FindByAccountAsync(account, ct) ?? throw new UnauthorizedAccessException();
        return await tournaments.FindOwnedAsync(id, player.Id, ct);
    }

    public async Task<IReadOnlyList<MatchDto>?> ListAsync(Guid id, CancellationToken ct)
    {
        var tournament = await OwnedAsync(id, ct);
        return tournament is null ? null : (await matches.ListAsync(id, ct)).Select(m => ToDto(m, tournament)).ToArray();
    }

    public async Task<MatchDto?> GetAsync(Guid id, Guid matchId, CancellationToken ct)
    {
        var tournament = await OwnedAsync(id, ct);
        if (tournament is null) return null;
        var match = await matches.FindAsync(id, matchId, ct);
        return match is null ? null : ToDto(match, tournament, true);
    }

    public async Task<MatchDto?> CreateAsync(Guid id, CreateMatch command, CancellationToken ct)
    {
        var tournament = await OwnedAsync(id, ct);
        if (tournament is null) return null;
        var participants = await registrations.ListParticipantsAsync(id, ct);
        var existing = await matches.ListAsync(id, ct);
        var match = TournamentMatch.Create(tournament, command.Round, command.PlayerOneId, command.PlayerTwoId,
            participants.Select(p => p.PlayerId).ToArray(), existing.ToArray(), tournament.OrganizerPlayerId, DateTimeOffset.UtcNow,
            (await byes.ListAsync(id, ct)).ToArray());
        await matches.AddAsync(match, ct);
        return ToDto(match, tournament);
    }

    public async Task<MatchDto?> RecordAsync(Guid id, Guid matchId, RecordMatchResult command, CancellationToken ct)
    {
        var tournament = await OwnedAsync(id, ct);
        if (tournament is null) return null;
        var match = await matches.FindAsync(id, matchId, ct);
        if (match is null) return null;
        if (command.ExpectedVersion is null) throw new TournamentRuleViolationException("Indicá la versión esperada del resultado.");
        match.RecordResult(tournament, command.Outcome, command.Kind, command.Reason, command.ExpectedVersion.Value,
            tournament.OrganizerPlayerId, DateTimeOffset.UtcNow);
        if (command.WithdrawPlayerIds is { Length: > 0 } withdrawals)
        {
            if (command.ExpectedVersion != 0 || command.ExpectedMatchesVersion is not int version ||
                withdrawals.Length > 2 || withdrawals.Distinct().Count() != withdrawals.Length ||
                withdrawals.Any(p => p != match.PlayerOneId && p != match.PlayerTwoId))
                throw new TournamentRuleViolationException("Solo podés retirar participantes al cargar el primer resultado de su partida.");
            var games = await matches.ListAsync(id, ct);
            var currentByes = await byes.ListAsync(id, ct);
            if (version != tournament.MatchesVersion)
                throw new TournamentConflictException("Los cruces o retiros cambiaron. Actualizá las partidas.");
            foreach (var player in withdrawals)
                tournament.ChangeWithdrawal(player, match.Round, false, null, tournament.MatchesVersion,
                    [match.PlayerOneId, match.PlayerTwoId], games, currentByes, tournament.OrganizerPlayerId, DateTimeOffset.UtcNow);
        }
        await matches.SaveAsync(ct);
        var saved = ToDto(match, tournament, true);
        if (command.ExpectedVersion != 0 || tournament.SwissRounds is not int planned ||
            tournament.Status != TournamentStatus.InProgress || tournament.CurrentPlayoff is not null)
            return saved;
        try
        {
            var active = await matches.ListAsync(id, ct);
            if (active.Any(m => m.Round > match.Round || m.CurrentResult is null)) return saved;
            var participants = await registrations.ListParticipantsAsync(id, ct);
            var assigned = await byes.ListAsync(id, ct);
            RoundProgress.EnsureComplete(participants.Select(p => p.PlayerId).ToArray(), active, assigned, tournament);
            var remaining = tournament.ActiveCount(participants.Count);
            if (remaining < 2 || (match.Round == planned && remaining < 8))
                return saved with { NextAction = "Finish" };
            if (match.Round == planned)
                return saved with { NextAction = tournament.TopEight == true ? "TopEight" : "Finish" };
            var generated = await swiss.GenerateAsync(id, new(match.Round + 1), ct);
            return saved with { GeneratedRound = generated?.Number };
        }
        catch (TournamentConflictException ex) { return saved with { AdvanceError = ex.Message }; }
        catch (TournamentRuleViolationException ex) { return saved with { AdvanceError = ex.Message }; }
    }

    internal static MatchDto ToDto(TournamentMatch match, Tournament tournament, bool history = false)
    {
        MatchResultDto Result(MatchResultRevision r)
        {
            var points = r.Points(tournament.StartedRules ?? throw new TournamentConflictException("Faltan reglas históricas."));
            return new(r.Number, r.Outcome, r.Kind, r.Reason, r.ActorPlayerId, r.RecordedAt, points.One, points.Two);
        }
        return new(match.Id, match.Round, match.PlayerOneId, match.PlayerTwoId, match.Version,
            match.CurrentResult is { } result ? Result(result) : null,
            history ? match.Results.OrderByDescending(r => r.Number).Select(Result).ToArray() : null, match.RoundRevision, match.IsSuperseded, MatchesVersion: tournament.MatchesVersion,
            OneWithdrawalRound: tournament.WithdrawalRound(match.PlayerOneId),
            TwoWithdrawalRound: tournament.WithdrawalRound(match.PlayerTwoId));
    }
}
