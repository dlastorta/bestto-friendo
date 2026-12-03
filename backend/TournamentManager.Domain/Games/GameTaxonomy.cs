namespace TournamentManager.Domain.Games;

public sealed class GameFormat
{
    private GameFormat() { }
    public Guid Id { get; private set; }
    public Guid GameId { get; private set; }
    public string Name { get; private set; } = "";
    public string NormalizedName { get; private set; } = "";
    public static GameFormat Create(Guid gameId, string? name)
    {
        var value = TaxonomyName.Validate(name);
        if (gameId == Guid.Empty) throw new GameRuleViolationException("El formato requiere un juego.");
        return new() { Id = Guid.NewGuid(), GameId = gameId, Name = value, NormalizedName = value.ToUpperInvariant() };
    }
}

public sealed class GameArchetype
{
    private GameArchetype() { }
    public Guid Id { get; private set; }
    public Guid GameId { get; private set; }
    public Guid? FormatId { get; private set; }
    public string Name { get; private set; } = "";
    public string NormalizedName { get; private set; } = "";
    public static GameArchetype Create(Guid gameId, GameFormat? format, string? name)
    {
        var value = TaxonomyName.Validate(name);
        if (gameId == Guid.Empty || (format is not null && format.GameId != gameId))
            throw new GameRuleViolationException("El arquetipo y su formato deben pertenecer al mismo juego.");
        return new() { Id = Guid.NewGuid(), GameId = gameId, FormatId = format?.Id, Name = value, NormalizedName = value.ToUpperInvariant() };
    }
}

internal static class TaxonomyName
{
    public static string Validate(string? name)
    {
        var value = (name ?? "").Trim();
        if (value.Length is < 2 or > 120) throw new GameRuleViolationException("El nombre debe tener entre 2 y 120 caracteres.");
        return value;
    }
}

public sealed class DeckClassification
{
    public Guid GameId { get; }
    public Guid? FormatId { get; }
    public string? FormatName { get; }
    public Guid? ArchetypeId { get; }
    public string? ArchetypeName { get; }
    public DeckClassification(Guid gameId, GameFormat? format, GameArchetype? archetype)
    {
        GameId = gameId;
        if ((format is not null && format.GameId != gameId) || (archetype is not null &&
            (archetype.GameId != gameId || (archetype.FormatId.HasValue && archetype.FormatId != format?.Id))))
            throw new GameRuleViolationException("La clasificación no corresponde al juego o formato elegido.");
        FormatId = format?.Id; FormatName = format?.Name;
        ArchetypeId = archetype?.Id; ArchetypeName = archetype?.Name;
    }
}
