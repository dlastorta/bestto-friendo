using TournamentManager.Domain.Games;

namespace TournamentManager.Application.Features.Games;

public sealed record EditGame(int? ExpectedVersion, int MinimumFactions, int MaximumFactions, FactionEdit[]? Factions);

public sealed class GameConflictException() : Exception("El catálogo cambió. Recargá la página antes de editar.");

public interface IGameEditor
{
    Task<Game?> LoadAsync(Guid id, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}

public sealed class EditGameHandler(IGameEditor editor)
{
    public async Task<GameDto?> HandleAsync(Guid id, EditGame command, CancellationToken ct)
    {
        var game = await editor.LoadAsync(id, ct);
        if (game is null) return null;
        if (command.ExpectedVersion != game.Version) throw new GameConflictException();
        game.EditFactions(command.Factions, command.MinimumFactions, command.MaximumFactions);
        await editor.SaveAsync(ct);
        return GameDto.From(game);
    }
}
