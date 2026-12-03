using TournamentManager.Application.Features.Identity;
using TournamentManager.Domain.Games;

namespace TournamentManager.Application.Features.Games;

public record TaxonomyDto(IReadOnlyList<GameFormat> Formats, IReadOnlyList<GameArchetype> Archetypes);
public record CreateFormat(string? Name);
public record CreateArchetype(string? Name, Guid? FormatId);
public interface IGameTaxonomy
{
    Task<TaxonomyDto> ListAsync(Guid gameId, CancellationToken ct);
    Task<GameFormat?> FindFormatAsync(Guid id, CancellationToken ct);
    Task<GameArchetype?> FindArchetypeAsync(Guid id, CancellationToken ct);
    Task AddFormatAsync(GameFormat format, CancellationToken ct);
    Task AddArchetypeAsync(GameArchetype archetype, CancellationToken ct);
}

public sealed class TaxonomyAccessDeniedException : Exception;
public sealed class TaxonomyConflictException : Exception
{
    public TaxonomyConflictException() : base("Ese nombre ya existe en el mismo juego y ámbito.") { }
}

public sealed class GameTaxonomyHandler(ICurrentAccount current, IGameCatalog games, IGameTaxonomy taxonomy)
{
    private async Task EnsureAdmin(Guid gameId, CancellationToken ct)
    {
        if (current.AccountId is null) throw new UnauthorizedAccessException();
        if (!current.CanManageCatalog) throw new TaxonomyAccessDeniedException();
        if (await games.FindAsync(gameId, ct) is null) throw new GameRuleViolationException("El juego no existe.");
    }
    public Task<TaxonomyDto> ListAsync(Guid gameId, CancellationToken ct) => taxonomy.ListAsync(gameId, ct);
    public async Task<GameFormat> CreateFormatAsync(Guid gameId, CreateFormat command, CancellationToken ct)
    {
        await EnsureAdmin(gameId, ct);
        var format = GameFormat.Create(gameId, command.Name);
        await taxonomy.AddFormatAsync(format, ct);
        return format;
    }
    public async Task<GameArchetype> CreateArchetypeAsync(Guid gameId, CreateArchetype command, CancellationToken ct)
    {
        await EnsureAdmin(gameId, ct);
        var format = command.FormatId is { } id ? await taxonomy.FindFormatAsync(id, ct)
            ?? throw new GameRuleViolationException("El formato no existe.") : null;
        var archetype = GameArchetype.Create(gameId, format, command.Name);
        await taxonomy.AddArchetypeAsync(archetype, ct);
        return archetype;
    }
}

public static class ClassificationResolver
{
    public static async Task<DeckClassification> ResolveAsync(IGameTaxonomy taxonomy, Guid gameId, Guid? formatId, Guid? archetypeId, CancellationToken ct)
    {
        var format = formatId is { } f ? await taxonomy.FindFormatAsync(f, ct)
            ?? throw new GameRuleViolationException("El formato no existe.") : null;
        var archetype = archetypeId is { } a ? await taxonomy.FindArchetypeAsync(a, ct)
            ?? throw new GameRuleViolationException("El arquetipo no existe.") : null;
        return new(gameId, format, archetype);
    }
}
