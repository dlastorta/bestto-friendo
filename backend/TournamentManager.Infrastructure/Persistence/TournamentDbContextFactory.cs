using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TournamentManager.Infrastructure.Persistence;

/// <summary>Migration tooling must explicitly choose its database, independently of HTTP tenant resolution.</summary>
public sealed class TournamentDbContextFactory : IDesignTimeDbContextFactory<TournamentDbContext>
{
    public TournamentDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__TournamentDb");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("Para migraciones, configurá ConnectionStrings__TournamentDb con la base que querés migrar.");
        return new TournamentDbContext(new DbContextOptionsBuilder<TournamentDbContext>().UseNpgsql(connection).Options);
    }
}
