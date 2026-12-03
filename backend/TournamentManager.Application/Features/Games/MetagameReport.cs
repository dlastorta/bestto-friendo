using TournamentManager.Domain.Tournaments;

namespace TournamentManager.Application.Features.Games;

public sealed record MetagameTournamentData(Guid Id, string Name, FrozenTournamentRules Rules, int Registrations,
    IReadOnlyList<ClassifiedParticipant> AuthorizedParticipants, IReadOnlyList<TournamentMatch> Matches);
public sealed record TournamentMetagame(Guid Id, string Name, int TotalRegistrations, int AuthorizedRegistrations,
    int ExcludedRegistrations, decimal WinPoints, decimal DrawPoints, decimal LossPoints, IReadOnlyList<FormatMetagame> Formats);
public sealed record MetagameReport(Guid GameId, IReadOnlyList<TournamentMetagame> Tournaments);
public interface IMetagameSource
{
    Task<IReadOnlyList<MetagameTournamentData>> ReadAsync(Guid gameId, Guid? tournamentId, CancellationToken ct);
}
public sealed class MetagameHandler(IMetagameSource source)
{
    public async Task<MetagameReport> GetAsync(Guid gameId, Guid? tournamentId, Guid? formatId, CancellationToken ct)
    {
        var data = await source.ReadAsync(gameId, tournamentId, ct);
        return new(gameId, data.Select(t => new TournamentMetagame(t.Id, t.Name, t.Registrations,
            t.AuthorizedParticipants.Count, t.Registrations - t.AuthorizedParticipants.Count,
            t.Rules.WinPoints, t.Rules.DrawPoints, t.Rules.LossPoints,
            Metagame.Calculate(t.AuthorizedParticipants.Where(p => formatId is null || p.FormatId == formatId).ToArray(), t.Matches, t.Rules))).ToArray());
    }
}
