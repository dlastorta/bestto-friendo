using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TournamentManager.Application.Features.Identity;
using TournamentManager.Domain.Players;
using TournamentManager.Infrastructure.Persistence;

namespace TournamentManager.Infrastructure.Identity;

internal sealed class ExternalAccounts(UserManager<IdentityUser<Guid>> users, TournamentDbContext db) : IExternalAccounts
{
    public async Task<AuthenticatedAccount?> GoogleAsync(string subject, string email, bool verified, string? displayName,
        Guid? linkAccountId, CancellationToken ct)
    {
        if (!verified || string.IsNullOrWhiteSpace(subject) || subject.Length > 128 ||
            string.IsNullOrWhiteSpace(email) || email.Length > 254) return null;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var linked = await users.FindByLoginAsync("Google", subject);
            IdentityUser<Guid>? account;
            if (linkAccountId is { } owner)
            {
                account = await users.FindByIdAsync(owner.ToString());
                if (account is null || !account.EmailConfirmed || await users.IsLockedOutAsync(account) ||
                    (linked is not null && linked.Id != owner)) return null;
                // One Google identity per account. Never replace a link silently.
                var logins = await users.GetLoginsAsync(account);
                if (logins.Any(l => l.LoginProvider == "Google" && l.ProviderKey != subject)) return null;
                if (linked is null && !(await users.AddLoginAsync(account, new("Google", subject, "Google"))).Succeeded) return null;
            }
            else if (linked is not null) account = linked;
            else
            {
                // Matching email is not evidence authorizing account linking.
                if (await users.FindByEmailAsync(email) is not null) return null;
                account = new() { Id = Guid.NewGuid(), UserName = email, Email = email, EmailConfirmed = true };
                if (!(await users.CreateAsync(account)).Succeeded) return null;
                if (!(await users.AddLoginAsync(account, new("Google", subject, "Google"))).Succeeded) return null;
                var name = (displayName ?? "Jugador").Trim();
                if (name.Length < 2) name = "Jugador";
                if (name.Length > 80) name = name[..80];
                db.Players.Add(Player.Create(account.Id, name));
                await db.SaveChangesAsync(ct);
            }
            if (!account.EmailConfirmed || await users.IsLockedOutAsync(account)) return null;
            await transaction.CommitAsync(ct);
            return new(account.Id, await users.IsInRoleAsync(account, "CatalogAdmin"),
                await users.IsInRoleAsync(account, "TournamentOrganizer"), account.SecurityStamp ?? "");
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" }) { return null; }
    }

    public async Task<AccountMethods?> MethodsAsync(Guid accountId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var account = await users.FindByIdAsync(accountId.ToString());
        return account is null ? null : new(await users.HasPasswordAsync(account),
            (await users.GetLoginsAsync(account)).Any(l => l.LoginProvider == "Google"));
    }
    public async Task<bool> UnlinkGoogleAsync(Guid accountId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var account = await users.FindByIdAsync(accountId.ToString());
        if (account is null || !account.EmailConfirmed || !await users.HasPasswordAsync(account)) return false;
        var login = (await users.GetLoginsAsync(account)).SingleOrDefault(l => l.LoginProvider == "Google");
        if (login is null || !(await users.RemoveLoginAsync(account, "Google", login.ProviderKey)).Succeeded) return false;
        // RemoveLogin rotates the security stamp; all sessions are invalidated.
        await transaction.CommitAsync(ct);
        return true;
    }
}
