using Microsoft.EntityFrameworkCore;
using TournamentManager.Domain.Tournaments;
using TournamentManager.Domain.Players;

namespace TournamentManager.Infrastructure.Persistence;

internal static class PlayoffMapping
{
    internal static void Configure(ModelBuilder model)
    {
        var tournament = model.Entity<Tournament>();
        tournament.Ignore(t => t.CurrentPlayoff);
        tournament.HasMany(t => t.Playoffs).WithOne().HasForeignKey(b => b.TournamentId).OnDelete(DeleteBehavior.Restrict);
        tournament.Navigation(t => t.Playoffs).HasField("_playoffs").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
        var bracket = model.Entity<PlayoffBracket>();
        bracket.ToTable("playoff_brackets");
        bracket.HasKey(b => b.Id);
        bracket.Property(b => b.Id).ValueGeneratedNever();
        bracket.HasIndex(b => new { b.TournamentId, b.Revision }).IsUnique();
        bracket.Property(b => b.Reason).HasMaxLength(500);
        bracket.Ignore(b => b.SeedOrder); bracket.Ignore(b => b.SourcePositions); bracket.Ignore(b => b.ChampionId);
        bracket.Property<Guid[]>("_seedOrder").HasColumnName("seed_order").HasColumnType("uuid[]").IsRequired();
        bracket.Property<int[]>("_sourcePositions").HasColumnName("source_positions").HasColumnType("integer[]").IsRequired();
        bracket.HasOne<Player>().WithMany().HasForeignKey(b => b.ActorPlayerId).OnDelete(DeleteBehavior.Restrict);
        bracket.HasMany(b => b.Matches).WithOne().HasForeignKey(m => m.BracketId).OnDelete(DeleteBehavior.Restrict);
        bracket.Navigation(b => b.Matches).HasField("_matches").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
        var match = model.Entity<PlayoffMatch>();
        match.ToTable("playoff_matches");
        match.HasKey(m => m.Id); match.Property(m => m.Id).ValueGeneratedNever();
        match.HasIndex(m => new { m.BracketId, m.Stage, m.Slot }).IsUnique();
        match.Property(m => m.Version).IsConcurrencyToken();
        match.Ignore(m => m.CurrentResult); match.Ignore(m => m.WinnerId);
        match.HasOne<Player>().WithMany().HasForeignKey(m => m.PlayerOneId).OnDelete(DeleteBehavior.Restrict);
        match.HasOne<Player>().WithMany().HasForeignKey(m => m.PlayerTwoId).OnDelete(DeleteBehavior.Restrict);
        match.HasMany(m => m.Results).WithOne().HasForeignKey(r => r.MatchId).OnDelete(DeleteBehavior.Restrict);
        match.Navigation(m => m.Results).HasField("_results").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
        var result = model.Entity<PlayoffResult>();
        result.ToTable("playoff_results"); result.HasKey(r => new { r.MatchId, r.Number });
        result.Property(r => r.Number).ValueGeneratedNever();
        result.Property(r => r.Outcome).HasMaxLength(30); result.Property(r => r.Kind).HasMaxLength(30);
        result.Property(r => r.Reason).HasMaxLength(500);
        var closure = model.Entity<TournamentLifecycleEvent>();
        closure.Ignore(e => e.PlayoffMatchIds); closure.Ignore(e => e.PlayoffResultNumbers);
        closure.Property<Guid[]>("_playoffMatchIds").HasColumnName("playoff_match_ids").HasColumnType("uuid[]").IsRequired();
        closure.Property<int[]>("_playoffResultNumbers").HasColumnName("playoff_result_numbers").HasColumnType("integer[]").IsRequired();
    }
}
