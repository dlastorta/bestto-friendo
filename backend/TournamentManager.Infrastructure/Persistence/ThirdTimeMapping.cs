using Microsoft.EntityFrameworkCore;
using TournamentManager.Domain.Players;
using TournamentManager.Domain.ThirdTime;
using TournamentManager.Domain.Tournaments;

namespace TournamentManager.Infrastructure.Persistence;

internal static class ThirdTimeMapping
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        var value = modelBuilder.Entity<ThirdTimeEvent>();
        value.ToTable("third_time_events");
        value.HasKey(e => e.TournamentId);
        value.Property(e => e.TournamentId).ValueGeneratedNever();
        value.Property(e => e.Version).IsConcurrencyToken();
        value.HasOne<Tournament>().WithOne().HasForeignKey<ThirdTimeEvent>(e => e.TournamentId).OnDelete(DeleteBehavior.Restrict);
        value.HasMany(e => e.Revisions).WithOne().HasForeignKey(r => r.TournamentId).OnDelete(DeleteBehavior.Restrict);
        value.Navigation(e => e.Revisions).HasField("revisions");
        value.HasMany(e => e.Entries).WithOne().HasForeignKey(e => e.TournamentId).OnDelete(DeleteBehavior.Restrict);
        value.Navigation(e => e.Entries).HasField("entries");
        var entry = modelBuilder.Entity<ThirdTimeEntry>();
        entry.ToTable("third_time_entries");
        entry.HasKey(e => e.Id);
        entry.Property(e => e.Id).ValueGeneratedNever();
        entry.HasIndex(e => new { e.TournamentId, e.Number }).IsUnique();
        entry.Property(e => e.Amount).HasPrecision(14, 2);
        entry.Property(e => e.Kind).HasMaxLength(16);
        entry.Property(e => e.Currency).HasMaxLength(3);
        entry.Property(e => e.Detail).HasMaxLength(500);
        entry.HasOne<Player>().WithMany().HasForeignKey(e => e.ActorPlayerId).OnDelete(DeleteBehavior.Restrict);
        var revision = modelBuilder.Entity<ThirdTimeRevision>();
        revision.ToTable("third_time_revisions");
        revision.HasKey(r => r.Id);
        revision.Property(r => r.Id).ValueGeneratedNever();
        revision.HasIndex(r => new { r.TournamentId, r.Number }).IsUnique();
        revision.Property(r => r.Name).HasMaxLength(120);
        revision.Property(r => r.Place).HasMaxLength(300);
        revision.Property(r => r.Response).HasMaxLength(20);
        revision.Property(r => r.Reason).HasMaxLength(500);
        revision.HasOne<Player>().WithMany().HasForeignKey(r => r.ActorPlayerId).OnDelete(DeleteBehavior.Restrict);
    }
}
