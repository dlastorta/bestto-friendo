using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Abstractions;
using TournamentManager.Application.Features.Games;
using TournamentManager.Infrastructure.Games;
using TournamentManager.Infrastructure.Health;
using TournamentManager.Infrastructure.Persistence;
using TournamentManager.Application.Features.Identity;
using TournamentManager.Infrastructure.Identity;
using TournamentManager.Application.Features.Decks;
using TournamentManager.Infrastructure.Decks;
using TournamentManager.Application.Features.Tournaments;
using TournamentManager.Infrastructure.Tournaments;

namespace TournamentManager.Infrastructure;

// Composition/registrations de infraestructura. EF Core no se referencia desde Application o Domain.
public static class DependencyInjection
{
    public static void MigrateInitialDatabase(this IConfiguration configuration)
    {
        using var db = new TournamentDbContext(new DbContextOptionsBuilder<TournamentDbContext>()
            .UseNpgsql(configuration.GetConnectionString("TournamentDb")).Options);
        db.Database.Migrate();
    }

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("TournamentDb");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Falta ConnectionStrings:TournamentDb. Configurá ConnectionStrings__TournamentDb.");
        }

        services.AddScoped<TournamentManager.Application.Features.Clients.CurrentClient>();
        services.AddScoped<TournamentManager.Application.Features.ThirdTime.IThirdTimeStore, TournamentManager.Infrastructure.ThirdTime.EfThirdTime>();
        services.AddScoped<TournamentManager.Application.Features.ThirdTime.IThirdTimeModuleAccess, TournamentManager.Infrastructure.ThirdTime.ThirdTimeModuleAccess>();
        services.AddScoped<TournamentManager.Application.Features.Clients.IClientDirectory, TournamentManager.Infrastructure.Clients.EfClientDirectory>();
        services.AddScoped<TournamentManager.Application.Features.Finance.ITournamentFinance, TournamentManager.Infrastructure.Finance.EfTournamentFinance>();
        services.AddScoped<TournamentManager.Application.Features.Finance.IClientModuleAccess, TournamentManager.Infrastructure.Finance.ClientModuleAccess>();
        services.AddDbContext<TournamentDbContext>((provider, options) =>
        {
            var client = provider.GetRequiredService<TournamentManager.Application.Features.Clients.CurrentClient>();
            var selected = configuration.GetConnectionString(client.Scope.ConnectionKey)
                ?? throw new InvalidOperationException("La conexión del cliente no está configurada.");
            if (!client.IsInitial && !string.Equals(new Npgsql.NpgsqlConnectionStringBuilder(selected).Database,
                client.Scope.DatabaseName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La conexión no corresponde a la base asignada al cliente.");
            options.UseNpgsql(selected);
        });
        services.AddIdentityCore<IdentityUser<Guid>>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.SignIn.RequireConfirmedEmail = true;
            options.Password.RequiredLength = 12;
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        }).AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<TournamentDbContext>().AddSignInManager().AddDefaultTokenProviders();
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(1));
        services.AddScoped<IAccountRecovery, AccountRecovery>();
        services.AddScoped<IExternalAccounts, ExternalAccounts>();
        services.AddHttpClient("AccountResend", client => client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false
            });
        services.AddScoped<IAccountEmail>(provider =>
            provider.GetRequiredService<IConfiguration>()["Accounts:EmailProvider"] switch
            {
                null or "Smtp" => ActivatorUtilities.CreateInstance<AccountEmail>(provider),
                "Resend" => ActivatorUtilities.CreateInstance<ResendAccountEmail>(provider),
                _ => throw new InvalidOperationException("Proveedor de correo de cuentas desconocido.")
            });
        services.AddSingleton(provider =>
        {
            var settings = provider.GetRequiredService<IConfiguration>();
            return new BetaInvitations(settings["Deployment:InvitedEmail"], settings["Deployment:InvitedOrganizers"],
                settings["Accounts:PublicBaseUrl"]);
        });
        services.AddScoped<IAccountAccess, AccountAccess>();
        services.AddScoped<IPlayerProfiles, PlayerProfiles>();
        services.AddScoped<IDatabaseReadinessProbe, PostgresReadinessProbe>();
        services.AddScoped<IGameCatalog, EfGameCatalog>();
        services.AddScoped<IGameEditor, EfGameCatalog>();
        services.AddScoped<IGameTaxonomy, EfGameTaxonomy>();
        services.AddScoped<IMetagameSource, EfMetagameSource>();
        services.AddScoped<IDeckLibrary, EfDeckLibrary>();
        services.AddScoped<ITournamentDrafts, EfTournamentDrafts>();
        services.AddScoped<IGuestRegistrationStore, EfTournamentRegistrations>();
        services.AddScoped<ITournamentRegistrations, EfTournamentRegistrations>();
        services.AddScoped<ITournamentMatches, EfTournamentMatches>();
        services.AddScoped<ITournamentByes, EfTournamentByes>();
        services.AddScoped<ISwissRounds, EfSwissRounds>();
        services.AddScoped<IPublishedTournaments, EfPublishedTournaments>();

        return services;
    }
}
