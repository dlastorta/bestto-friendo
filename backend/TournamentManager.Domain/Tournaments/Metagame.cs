namespace TournamentManager.Domain.Tournaments;

public sealed record ClassifiedParticipant(Guid PlayerId, Guid? FormatId, string? FormatName, Guid? ArchetypeId, string? ArchetypeName);
public sealed record ArchetypePerformance(Guid? ArchetypeId, string Name, int Registrations, decimal Popularity,
    int Wins, int Draws, int Losses, decimal Points)
{
    public int Played => Wins + Draws + Losses;
}
public sealed record FormatMetagame(Guid? FormatId, string Name, int Registrations, IReadOnlyList<ArchetypePerformance> Archetypes);

public static class Metagame
{
    // Only participants with current consent enter this calculation. Opponents need not disclose a deck.
    public static IReadOnlyList<FormatMetagame> Calculate(IReadOnlyList<ClassifiedParticipant> participants,
        IReadOnlyList<TournamentMatch> matches, FrozenTournamentRules rules)
    {
        var played = matches.Where(m => !m.IsSuperseded && m.CurrentResult?.Kind == "Played").ToArray();
        return participants.GroupBy(p => p.FormatId).Select(format =>
        {
            var entries = format.ToArray();
            var groups = entries.GroupBy(p => p.ArchetypeId).Select(archetype =>
            {
                var ids = archetype.Select(p => p.PlayerId).ToHashSet();
                int wins = 0, draws = 0, losses = 0;
                decimal points = 0;
                foreach (var match in played)
                {
                    var result = match.CurrentResult!;
                    var score = result.Points(rules);
                    if (ids.Contains(match.PlayerOneId)) Add(result.Outcome == "PlayerOneWin", result.Outcome == "Draw", score.One);
                    if (ids.Contains(match.PlayerTwoId)) Add(result.Outcome == "PlayerTwoWin", result.Outcome == "Draw", score.Two);
                }
                void Add(bool won, bool draw, decimal score)
                {
                    if (draw) draws++; else if (won) wins++; else losses++;
                    points += score;
                }
                var count = archetype.Count();
                return new ArchetypePerformance(archetype.Key, archetype.First().ArchetypeName ?? "Sin clasificar",
                    count, 100m * count / entries.Length, wins, draws, losses, points);
            }).OrderByDescending(a => a.Registrations).ThenBy(a => a.Name).ToArray();
            return new FormatMetagame(format.Key, entries[0].FormatName ?? "Sin formato", entries.Length, groups);
        }).OrderBy(f => f.Name).ToArray();
    }
}
