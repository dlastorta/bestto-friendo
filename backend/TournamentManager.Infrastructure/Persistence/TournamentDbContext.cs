using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using TournamentManager.Domain.Games;
using TournamentManager.Domain.Players;
using TournamentManager.Domain.Decks;
using TournamentManager.Domain.Tournaments;

namespace TournamentManager.Infrastructure.Persistence;

// Todo lo concerniente a EF se mantiene encapsulado en Infrastructure.
public sealed class TournamentDbContext(DbContextOptions<TournamentDbContext> options)
    : IdentityDbContext<IdentityUser<Guid>, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Game> Games => Set<Game>();
    public DbSet<Player> Players => Set<Player>();
    public DbSet<Deck> Decks => Set<Deck>();
    public DbSet<Tournament> Tournaments => Set<Tournament>();
    public DbSet<TournamentRegistration> Registrations => Set<TournamentRegistration>();
    public DbSet<TournamentMatch> Matches => Set<TournamentMatch>();
    public DbSet<TournamentBye> Byes => Set<TournamentBye>();
    public DbSet<SwissRound> SwissRounds => Set<SwissRound>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ThirdTimeMapping.Configure(modelBuilder);
        var ledger = modelBuilder.Entity<TournamentManager.Domain.Finance.TournamentLedger>();
        ledger.ToTable("tournament_ledgers");
        ledger.HasKey(l => l.TournamentId);
        ledger.Property(l => l.TournamentId).ValueGeneratedNever();
        ledger.Property(l => l.Currency).HasMaxLength(3);
        ledger.Property(l => l.EntryFee).HasPrecision(18, 2);
        ledger.Property(l => l.Version).IsConcurrencyToken();
        ledger.Ignore(l => l.Active); ledger.Ignore(l => l.Income); ledger.Ignore(l => l.Expenses); ledger.Ignore(l => l.CashBalance);
        ledger.HasOne<Tournament>().WithOne().HasForeignKey<TournamentManager.Domain.Finance.TournamentLedger>(l => l.TournamentId).OnDelete(DeleteBehavior.Restrict);
        ledger.HasMany(l => l.Entries).WithOne().HasForeignKey(e => e.TournamentId).OnDelete(DeleteBehavior.Restrict);
        ledger.Navigation(l => l.Entries).HasField("entries");
        ledger.Ignore(l => l.CurrentBudget);
        ledger.HasMany(l => l.Budgets).WithOne().HasForeignKey(b => b.TournamentId).OnDelete(DeleteBehavior.Restrict);
        ledger.Navigation(l => l.Budgets).HasField("budgets");
        var budget = modelBuilder.Entity<TournamentManager.Domain.Finance.BudgetRevision>();
        budget.ToTable("tournament_budget_revisions");
        budget.HasKey(b => new { b.TournamentId, b.Revision });
        budget.Property(b => b.Revision).ValueGeneratedNever();
        budget.Property(b => b.Currency).HasMaxLength(3);
        budget.Property(b => b.ReservePercent).HasPrecision(5, 2);
        budget.Property(b => b.Reason).HasMaxLength(500);
        budget.Property(b => b.PreviousEntryFee).HasPrecision(18, 2);
        budget.Property(b => b.AppliedEntryFee).HasPrecision(18, 2);
        budget.Ignore(b => b.Total); budget.Ignore(b => b.SuggestedEntryFee);
        budget.HasOne<Player>().WithMany().HasForeignKey(b => b.ActorPlayerId).OnDelete(DeleteBehavior.Restrict);
        budget.OwnsMany(b => b.Lines, lines =>
        {
            lines.ToTable("tournament_budget_lines");
            lines.WithOwner().HasForeignKey("TournamentId", "Revision");
            lines.HasKey("TournamentId", "Revision", "Category");
            lines.Property(l => l.Category).HasMaxLength(80);
            lines.Property(l => l.Amount).HasPrecision(18, 2);
        });
        budget.Navigation(b => b.Lines).HasField("lines");
        var entry = modelBuilder.Entity<TournamentManager.Domain.Finance.LedgerEntry>();
        entry.ToTable("ledger_entries"); entry.HasKey(e => e.Id); entry.Property(e => e.Id).ValueGeneratedNever();
        entry.Property(e => e.Kind).HasMaxLength(20); entry.Property(e => e.Amount).HasPrecision(18, 2);
        entry.Property(e => e.Category).HasMaxLength(80); entry.Property(e => e.Description).HasMaxLength(300);
        entry.Property(e => e.VoidReason).HasMaxLength(500);
        entry.HasMany(e => e.Receipts).WithOne().HasForeignKey(r => r.EntryId).OnDelete(DeleteBehavior.Restrict);
        entry.Navigation(e => e.Receipts).HasField("receipts");
        var receipt = modelBuilder.Entity<TournamentManager.Domain.Finance.ExpenseReceipt>();
        receipt.ToTable("expense_receipts"); receipt.HasKey(r => r.Id); receipt.Property(r => r.Id).ValueGeneratedNever();
        receipt.HasIndex(r => new { r.EntryId, r.Revision }).IsUnique();
        receipt.Property(r => r.FileName).HasMaxLength(180); receipt.Property(r => r.MediaType).HasMaxLength(40);
        receipt.Property(r => r.Sha256).HasMaxLength(64); receipt.Property(r => r.Reason).HasMaxLength(500);
        receipt.HasOne<Player>().WithMany().HasForeignKey(r => r.ActorPlayerId).OnDelete(DeleteBehavior.Restrict);
        var content = modelBuilder.Entity<TournamentManager.Infrastructure.Finance.ReceiptContent>();
        content.ToTable("expense_receipt_contents"); content.HasKey(r => r.ReceiptId);
        content.Property(r => r.ReceiptId).ValueGeneratedNever();
        content.HasOne<TournamentManager.Domain.Finance.ExpenseReceipt>().WithOne()
            .HasForeignKey<TournamentManager.Infrastructure.Finance.ReceiptContent>(r => r.ReceiptId).OnDelete(DeleteBehavior.Restrict);
        entry.HasOne<Player>().WithMany().HasForeignKey(e => e.PlayerId).OnDelete(DeleteBehavior.Restrict);
        entry.HasOne<Player>().WithMany().HasForeignKey(e => e.ActorPlayerId).OnDelete(DeleteBehavior.Restrict);
        entry.HasOne<Player>().WithMany().HasForeignKey(e => e.VoidedBy).OnDelete(DeleteBehavior.Restrict);
        var client = modelBuilder.Entity<TournamentManager.Domain.Clients.Client>();
        client.ToTable("platform_clients");
        client.HasKey(c => c.Id);
        client.Property(c => c.Name).HasMaxLength(120);
        client.Property(c => c.Host).HasMaxLength(253);
        client.Property(c => c.Origin).HasMaxLength(300);
        client.Property(c => c.ConnectionKey).HasMaxLength(80);
        client.Property(c => c.DatabaseName).HasMaxLength(63);
        client.HasIndex(c => c.DatabaseName).IsUnique();
        client.Property(c => c.Version).IsConcurrencyToken();
        client.HasIndex(c => c.Host).IsUnique();
        client.HasIndex(c => c.ConnectionKey).IsUnique();
        client.HasMany(c => c.Changes).WithOne().HasForeignKey(c => c.ClientId).OnDelete(DeleteBehavior.Restrict);
        client.Navigation(c => c.Changes).HasField("changes");
        var change = modelBuilder.Entity<TournamentManager.Domain.Clients.ModuleChange>();
        change.ToTable("platform_module_changes");
        change.HasKey(c => new { c.ClientId, c.Version });
        change.Property(c => c.Version).ValueGeneratedNever();
        change.Property(c => c.Module).HasMaxLength(30).HasDefaultValue("Finance");
        client.HasData(new { Id = TournamentManager.Domain.Clients.Client.InitialId,
            Name = "Cliente inicial", Origin = "http://localhost:5173", Host = "localhost",
            ConnectionKey = "TournamentDb", DatabaseName = "__initial__", FinanceEnabled = false, ThirdTimeEnabled = false, Version = 0 });
        PlayoffMapping.Configure(modelBuilder);
        var format = modelBuilder.Entity<GameFormat>();
        format.ToTable("game_formats");
        format.HasKey(x => x.Id);
        format.Property(x => x.Id).ValueGeneratedNever();
        format.Property(x => x.Name).HasMaxLength(120);
        format.Property(x => x.NormalizedName).HasMaxLength(120);
        format.HasIndex(x => new { x.GameId, x.NormalizedName }).IsUnique();
        format.HasOne<Game>().WithMany().HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.Restrict);
        var archetype = modelBuilder.Entity<GameArchetype>();
        archetype.ToTable("game_archetypes");
        archetype.HasKey(x => x.Id);
        archetype.Property(x => x.Id).ValueGeneratedNever();
        archetype.Property(x => x.Name).HasMaxLength(120);
        archetype.Property(x => x.NormalizedName).HasMaxLength(120);
        archetype.HasIndex(x => new { x.GameId, x.FormatId, x.NormalizedName }).IsUnique().AreNullsDistinct(false);
        archetype.HasOne<Game>().WithMany().HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.Restrict);
        archetype.HasOne<GameFormat>().WithMany().HasForeignKey(x => x.FormatId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<DeckRevision>().Property(x => x.FormatName).HasMaxLength(120);
        modelBuilder.Entity<DeckRevision>().Property(x => x.ArchetypeName).HasMaxLength(120);
        modelBuilder.Entity<TournamentDeckSnapshot>().Property(x => x.FormatName).HasMaxLength(120);
        modelBuilder.Entity<TournamentDeckSnapshot>().Property(x => x.ArchetypeName).HasMaxLength(120);
        var round = modelBuilder.Entity<SwissRound>();
        round.ToTable("swiss_rounds");
        round.HasKey(r => new { r.TournamentId, r.Number, r.Revision });
        round.Property(r => r.Revision).HasDefaultValue(1).ValueGeneratedNever();
        round.Property(r => r.Reason).HasMaxLength(500).IsRequired();
        round.HasQueryFilter(r => !r.IsSuperseded);
        round.Property(r => r.Number).ValueGeneratedNever();
        round.Ignore(r => r.ParticipantOrder);
        round.Property<Guid[]>("_participantOrder").HasColumnName("participant_order").HasColumnType("uuid[]").IsRequired();
        round.HasOne<Tournament>().WithMany().HasForeignKey(r => r.TournamentId).OnDelete(DeleteBehavior.Restrict);
        round.HasOne<Player>().WithMany().HasForeignKey(r => r.ActorPlayerId).OnDelete(DeleteBehavior.Restrict);
        var bye = modelBuilder.Entity<TournamentBye>();
        bye.ToTable("tournament_byes");
        bye.HasKey(b => b.Id);
        bye.Property(b => b.Id).ValueGeneratedNever();
        bye.HasQueryFilter(b => !b.IsSuperseded);
        bye.Property(b => b.RoundRevision).HasDefaultValue(1).ValueGeneratedNever();
        bye.HasIndex(b => new { b.TournamentId, b.Round }).IsUnique().HasFilter("NOT \"IsSuperseded\"");
        bye.HasIndex(b => new { b.TournamentId, b.PlayerId }).IsUnique().HasFilter("NOT \"IsSuperseded\"");
        bye.HasOne<Tournament>().WithMany().HasForeignKey(b => b.TournamentId).OnDelete(DeleteBehavior.Restrict);
        bye.HasOne<Player>().WithMany().HasForeignKey(b => b.PlayerId).OnDelete(DeleteBehavior.Restrict);
        bye.HasOne<Player>().WithMany().HasForeignKey(b => b.ActorPlayerId).OnDelete(DeleteBehavior.Restrict);
        var match = modelBuilder.Entity<TournamentMatch>();
        match.ToTable("tournament_matches");
        match.HasQueryFilter(m => !m.IsSuperseded);
        match.Property(m => m.RoundRevision).HasDefaultValue(1).ValueGeneratedNever();
        match.HasKey(m => m.Id);
        match.Property(m => m.Id).ValueGeneratedNever();
        match.Property(m => m.Version).IsConcurrencyToken();
        match.HasIndex(m => new { m.TournamentId, m.Round });
        match.HasOne<Tournament>().WithMany().HasForeignKey(m => m.TournamentId).OnDelete(DeleteBehavior.Restrict);
        match.HasOne<Player>().WithMany().HasForeignKey(m => m.PlayerOneId).OnDelete(DeleteBehavior.Restrict);
        match.HasOne<Player>().WithMany().HasForeignKey(m => m.PlayerTwoId).OnDelete(DeleteBehavior.Restrict);
        match.Ignore(m => m.CurrentResult);
        match.HasMany(m => m.Results).WithOne().HasForeignKey(r => r.MatchId).OnDelete(DeleteBehavior.Restrict);
        match.Navigation(m => m.Results).HasField("_results").UsePropertyAccessMode(PropertyAccessMode.Field);
        var result = modelBuilder.Entity<MatchResultRevision>();
        result.ToTable("match_result_revisions");
        result.HasKey(r => new { r.MatchId, r.Number });
        result.Property(r => r.Number).ValueGeneratedNever();
        result.Property(r => r.Outcome).HasMaxLength(30).IsRequired();
        result.Property(r => r.Kind).HasMaxLength(30).IsRequired();
        result.Property(r => r.Reason).HasMaxLength(500).IsRequired();
        var tournament = modelBuilder.Entity<Tournament>();
        tournament.ToTable("tournaments");
        tournament.HasKey(item => item.Id);
        tournament.Property(item => item.Id).ValueGeneratedNever();
        tournament.Property(item => item.PublicationVersion).IsConcurrencyToken();
        tournament.Property(item => item.Name).HasMaxLength(120).IsRequired();
        tournament.Property(item => item.Status).HasConversion<string>().HasMaxLength(30).IsRequired().IsConcurrencyToken();
        tournament.HasOne(t => t.StartedRules).WithOne().HasForeignKey<FrozenTournamentRules>(r => r.TournamentId).OnDelete(DeleteBehavior.Restrict);
        var frozen = modelBuilder.Entity<FrozenTournamentRules>();
        frozen.ToTable("tournament_started_rules");
        frozen.HasKey(r => r.TournamentId);
        frozen.Property(r => r.TournamentId).ValueGeneratedNever();
        frozen.Property(r => r.WinPoints).HasPrecision(9, 2);
        frozen.Property(r => r.DrawPoints).HasPrecision(9, 2);
        frozen.Property(r => r.LossPoints).HasPrecision(9, 2);
        frozen.Property(r => r.ByePoints).HasPrecision(9, 2);
        frozen.Ignore(r => r.TieBreakers);
        frozen.Property<string[]>("_tieBreakers").HasColumnName("tie_breakers").HasColumnType("text[]").IsRequired();
        tournament.Property(item => item.RulesVersion).IsConcurrencyToken();
        tournament.Property(item => item.MatchesVersion).IsConcurrencyToken();
        tournament.Property(item => item.ResultsVersion).IsConcurrencyToken();
        tournament.Property(item => item.LifecycleVersion).IsConcurrencyToken();
        tournament.HasMany(t => t.Lifecycle).WithOne().HasForeignKey(e => e.TournamentId).OnDelete(DeleteBehavior.Restrict);
        tournament.Navigation(t => t.Lifecycle).HasField("_lifecycle").UsePropertyAccessMode(PropertyAccessMode.Field);
        tournament.HasMany(t => t.Withdrawals).WithOne().HasForeignKey(w => w.TournamentId).OnDelete(DeleteBehavior.Restrict);
        tournament.Navigation(t => t.Withdrawals).HasField("_withdrawals").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
        var withdrawal = modelBuilder.Entity<TournamentWithdrawal>();
        withdrawal.ToTable("tournament_withdrawals");
        withdrawal.HasKey(w => new { w.TournamentId, w.Number });
        withdrawal.Property(w => w.Number).ValueGeneratedNever();
        withdrawal.Property(w => w.Reason).HasMaxLength(500).IsRequired();
        var lifecycle = modelBuilder.Entity<TournamentLifecycleEvent>();
        lifecycle.ToTable("tournament_lifecycle_events");
        lifecycle.HasKey(e => new { e.TournamentId, e.Number });
        lifecycle.Property(e => e.Number).ValueGeneratedNever();
        lifecycle.Property(e => e.Kind).HasMaxLength(30).IsRequired();
        lifecycle.Property(e => e.Reason).HasMaxLength(500).IsRequired();
        lifecycle.Ignore(e => e.MatchIds); lifecycle.Ignore(e => e.ResultNumbers); lifecycle.Ignore(e => e.ByeIds);
        lifecycle.Property<Guid[]>("_matchIds").HasColumnName("match_ids").HasColumnType("uuid[]").IsRequired();
        lifecycle.Property<int[]>("_resultNumbers").HasColumnName("result_numbers").HasColumnType("integer[]").IsRequired();
        lifecycle.Property<Guid[]>("_byeIds").HasColumnName("bye_ids").HasColumnType("uuid[]").IsRequired();
        tournament.Property(item => item.ParticipationVersion).IsConcurrencyToken();
        tournament.Property(item => item.RegistrationToken).IsConcurrencyToken();
        tournament.HasIndex(item => item.RegistrationToken).IsUnique();
        var registration = modelBuilder.Entity<TournamentRegistration>();
        registration.ToTable("tournament_registrations");
        registration.HasKey(r => r.Id);
        registration.HasOne<Player>().WithMany().HasForeignKey(r => r.RegisteredByOrganizerId).OnDelete(DeleteBehavior.Restrict);
        registration.Property(r => r.VisibilityVersion).IsConcurrencyToken();
        registration.Property(r => r.Id).ValueGeneratedNever();
        registration.HasIndex(r => new { r.TournamentId, r.PlayerId }).IsUnique();
        registration.HasOne<Tournament>().WithMany().HasForeignKey(r => r.TournamentId).OnDelete(DeleteBehavior.Restrict);
        registration.HasOne<Player>().WithMany().HasForeignKey(r => r.PlayerId).OnDelete(DeleteBehavior.Restrict);
        registration.Ignore(r => r.Snapshot);
        registration.HasMany(r => r.Snapshots).WithOne().HasForeignKey(s => s.RegistrationId).OnDelete(DeleteBehavior.Restrict);
        registration.Navigation(r => r.Snapshots).HasField("_snapshots").UsePropertyAccessMode(PropertyAccessMode.Field);
        var snapshot = modelBuilder.Entity<TournamentDeckSnapshot>();
        snapshot.ToTable("tournament_deck_snapshots");
        snapshot.HasKey(s => new { s.RegistrationId, s.Number });
        snapshot.Property(s => s.Number).ValueGeneratedNever();
        snapshot.Property(s => s.Reason).HasMaxLength(500).IsRequired();
        snapshot.Property(s => s.RegistrationId).ValueGeneratedNever();
        snapshot.Property(s => s.Name).HasMaxLength(120).IsRequired();
        snapshot.Property(s => s.ListText).IsRequired();
        snapshot.Ignore(s => s.FactionIds);
        snapshot.Property<Guid[]>("_factionIds").HasColumnName("faction_ids").HasColumnType("uuid[]").IsRequired();
        snapshot.HasOne<DeckRevision>().WithMany().HasForeignKey(s => new { s.SourceDeckId, s.SourceRevision }).OnDelete(DeleteBehavior.Restrict);
        tournament.HasOne(item => item.Rules).WithOne().HasForeignKey<TournamentRules>(item => item.TournamentId).OnDelete(DeleteBehavior.Cascade);
        var rules = modelBuilder.Entity<TournamentRules>();
        rules.ToTable("tournament_rules");
        rules.HasKey(item => item.TournamentId);
        rules.Property(item => item.TournamentId).ValueGeneratedNever();
        rules.Property(item => item.WinPoints).HasPrecision(9, 2);
        rules.Property(item => item.DrawPoints).HasPrecision(9, 2);
        rules.Property(item => item.LossPoints).HasPrecision(9, 2);
        rules.Property(item => item.ByePoints).HasPrecision(9, 2);
        rules.Ignore(item => item.TieBreakers);
        rules.Property<string[]>("_tieBreakers").HasColumnName("tie_breakers").HasColumnType("text[]").IsRequired();
        tournament.HasIndex(item => new { item.OrganizerPlayerId, item.GameId });
        tournament.HasOne<Player>().WithMany().HasForeignKey(item => item.OrganizerPlayerId).OnDelete(DeleteBehavior.Restrict);
        tournament.HasOne<Game>().WithMany().HasForeignKey(item => item.GameId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<IdentityRole<Guid>>().HasData(new IdentityRole<Guid>
        {
            Id = Guid.Parse("781621bb-bde8-442c-b945-d6767f49271a"),
            Name = "TournamentOrganizer", NormalizedName = "TOURNAMENTORGANIZER",
            ConcurrencyStamp = "dce35fe0-3322-40e2-8f26-1c37a3f901c6"
        });
        var deck = modelBuilder.Entity<Deck>();
        deck.ToTable("decks");
        deck.HasKey(item => item.Id);
        deck.Property(item => item.Id).ValueGeneratedNever();
        deck.Property(item => item.Version).IsConcurrencyToken();
        deck.Ignore(item => item.CurrentRevision);
        deck.HasIndex(item => new { item.OwnerPlayerId, item.GameId, item.IsArchived });
        deck.HasOne<Player>().WithMany().HasForeignKey(item => item.OwnerPlayerId).OnDelete(DeleteBehavior.Restrict);
        deck.HasOne<Game>().WithMany().HasForeignKey(item => item.GameId).OnDelete(DeleteBehavior.Restrict);
        deck.HasMany(item => item.Revisions).WithOne().HasForeignKey(item => item.DeckId).OnDelete(DeleteBehavior.Restrict);
        deck.Navigation(item => item.Revisions).HasField("_revisions").UsePropertyAccessMode(PropertyAccessMode.Field);
        var revision = modelBuilder.Entity<DeckRevision>();
        revision.ToTable("deck_revisions");
        revision.HasKey(item => new { item.DeckId, item.Number });
        revision.Property(item => item.Number).ValueGeneratedNever();
        revision.Property(item => item.Name).HasMaxLength(120).IsRequired();
        revision.Property(item => item.ListText).IsRequired();
        revision.Ignore(item => item.FactionIds);
        revision.Ignore(item => item.FactionNames);
        revision.Property<string[]>("_factionNames").HasColumnName("faction_names").HasColumnType("text[]").IsRequired();
        revision.Property<Guid[]>("_factionIds").HasColumnName("faction_ids").HasColumnType("uuid[]").IsRequired();
        modelBuilder.Entity<IdentityRole<Guid>>().HasData(new IdentityRole<Guid>
        {
            Id = Guid.Parse("663147a8-7ec9-44dd-955c-ce06653cdf45"),
            Name = "CatalogAdmin", NormalizedName = "CATALOGADMIN",
            ConcurrencyStamp = "31a9e412-2e67-4420-bcb1-9cb2f84e11cc"
        });
        modelBuilder.Entity<IdentityUser<Guid>>().HasIndex(account => account.NormalizedEmail).IsUnique();
        var player = modelBuilder.Entity<Player>();
        player.ToTable("players");
        player.HasKey(item => item.Id);
        player.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        player.Property(item => item.AccountId).HasColumnName("account_id");
        player.Property(item => item.DisplayName).HasColumnName("display_name").HasMaxLength(80).IsRequired();
        player.HasIndex(item => item.AccountId).IsUnique();
        player.HasOne<IdentityUser<Guid>>().WithOne().HasForeignKey<Player>(item => item.AccountId)
            .OnDelete(DeleteBehavior.Restrict);

        var game = modelBuilder.Entity<Game>();
        game.ToTable("games");
        game.HasKey(item => item.Id);
        game.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        game.Property(item => item.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
        game.Property(item => item.NormalizedName).HasColumnName("normalized_name").HasMaxLength(120).IsRequired();
        game.Property(item => item.MinimumFactions).HasColumnName("minimum_factions");
        game.Property(item => item.MaximumFactions).HasColumnName("maximum_factions");
        game.Property(item => item.Version).HasColumnName("version").IsConcurrencyToken();
        game.HasIndex(item => item.NormalizedName).IsUnique().HasDatabaseName("ux_games_normalized_name");

        game.HasMany(item => item.Factions)
            .WithOne()
            .HasForeignKey(item => item.GameId)
            .OnDelete(DeleteBehavior.Cascade);
        game.Navigation(item => item.Factions).HasField("_factions").UsePropertyAccessMode(PropertyAccessMode.Field);

        var faction = modelBuilder.Entity<GameFaction>();
        faction.ToTable("game_factions");
        faction.HasKey(item => item.Id);
        faction.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        faction.Property(item => item.GameId).HasColumnName("game_id");
        faction.Property(item => item.Disabled).HasColumnName("disabled");
        faction.Property(item => item.Name).HasColumnName("name").HasMaxLength(80).IsRequired();
        faction.Property(item => item.NormalizedName).HasColumnName("normalized_name").HasMaxLength(80).IsRequired();
        faction.HasIndex(item => new { item.GameId, item.NormalizedName })
            .IsUnique().HasDatabaseName("ux_game_factions_game_name");
    }
}
