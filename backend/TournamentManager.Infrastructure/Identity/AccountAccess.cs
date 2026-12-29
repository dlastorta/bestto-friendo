using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TournamentManager.Application.Features.Identity;
using TournamentManager.Domain.Players;
using TournamentManager.Infrastructure.Persistence;

namespace TournamentManager.Infrastructure.Identity;

internal sealed class AccountAccess(
    UserManager<IdentityUser<Guid>> users,
    SignInManager<IdentityUser<Guid>> signIn,
    TournamentDbContext context, IAccountRecovery recovery) : IAccountAccess
{
    // Same Identity hash format and work factor as a real password, generated once per process.
    static AccountAccess() { }
    private static readonly IdentityUser<Guid> Dummy = new();
    private static readonly string DummyHash = new PasswordHasher<IdentityUser<Guid>>()
        .HashPassword(Dummy, Guid.NewGuid().ToString("N"));

    public async Task<AccountResult> RegisterAsync(string email, string password, Player player, CancellationToken ct)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        var account = new IdentityUser<Guid> { Id = player.AccountId ?? throw new InvalidOperationException("Un invitado no tiene credenciales."), UserName = email, Email = email };
        try
        {
            var result = await users.CreateAsync(account, password);
            if (!result.Succeeded)
                return new(null, result.Errors.GroupBy(error => error.Code)
                    .ToDictionary(group => group.Key, group => group.Select(error => error.Description).ToArray()),
                    result.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"));

            context.Players.Add(player);
            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            await recovery.RequestAsync(email, false, ct);
            return new(account.Id, new Dictionary<string, string[]>());
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return new(null, new Dictionary<string, string[]> { ["email"] = ["Ya existe una cuenta con ese email."] }, true);
        }
    }

    public async Task<AuthenticatedAccount?> AuthenticateAsync(string? email, string password, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var account = email is null ? null : await users.FindByEmailAsync(email.Trim());
        if (account is null || !account.EmailConfirmed || account.PasswordHash is null || await users.IsLockedOutAsync(account))
        {
            _ = users.PasswordHasher.VerifyHashedPassword(Dummy, DummyHash, password);
            return null;
        }
        var result = await signIn.CheckPasswordSignInAsync(account, password, lockoutOnFailure: true);
        return result.Succeeded ? new(account.Id, await users.IsInRoleAsync(account, "CatalogAdmin"),
            await users.IsInRoleAsync(account, "TournamentOrganizer"), account.SecurityStamp ?? "") : null;
    }

    public async Task<AuthenticatedAccount?> FindAccountAsync(Guid accountId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var account = await users.FindByIdAsync(accountId.ToString());
        // Lockout limits new sign-ins. Existing cookies still require confirmation and a valid security stamp.
        if (account is null || !account.EmailConfirmed) return null;
        return new(account.Id, await users.IsInRoleAsync(account, "CatalogAdmin"),
            await users.IsInRoleAsync(account, "TournamentOrganizer"), account.SecurityStamp ?? "");
    }
}

internal sealed class PlayerProfiles(TournamentDbContext context) : IPlayerProfiles
{
    public Task<Player?> FindByAccountAsync(Guid accountId, CancellationToken ct) =>
        context.Players.SingleOrDefaultAsync(player => player.AccountId == accountId, ct);

    public async Task SaveAsync(Player player, CancellationToken ct) => await context.SaveChangesAsync(ct);
}
