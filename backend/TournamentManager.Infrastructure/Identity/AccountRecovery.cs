using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TournamentManager.Application.Features.Identity;

namespace TournamentManager.Infrastructure.Identity;

internal sealed class AccountRecovery(TournamentManager.Infrastructure.Persistence.TournamentDbContext db,
    UserManager<IdentityUser<Guid>> users, IAccountEmail mail,
    IConfiguration configuration, ILogger<AccountRecovery> logger,
    TournamentManager.Application.Features.Clients.CurrentClient client) : IAccountRecovery
{
    public async Task RequestAsync(string? email, bool reset, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 254) return;
        var account = await users.FindByEmailAsync(email.Trim());
        if (account is null || (reset ? !account.EmailConfirmed : account.EmailConfirmed)) return;
        var token = reset ? await users.GeneratePasswordResetTokenAsync(account) : await users.GenerateEmailConfirmationTokenAsync(account);
        var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var origin = string.IsNullOrEmpty(client.Scope.Origin)
            ? configuration["Accounts:PublicBaseUrl"] ?? "http://localhost:5173" : client.Scope.Origin;
        var link = origin.TrimEnd('/') + "/#account-" + (reset ? "reset" : "confirm") + "?email=" + Uri.EscapeDataString(account.Email!) + "&token=" + encoded;
        try { await mail.SendAsync(account.Email!, reset ? "Recuperar tu cuenta" : "Verificar tu email",
            $"Abrí este enlace para {(reset ? "elegir una nueva contraseña" : "verificar tu email")}:\n{link}\nEl enlace vence en una hora. Si no lo solicitaste, ignorá este mensaje.", ct); }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // Do not log addresses, credentials, links or SMTP payloads, nor reveal account existence in HTTP responses.
            logger.LogError("No se pudo entregar un correo de cuenta. Revisá la configuración del transporte. Tipo: {Type}", ex.GetType().Name);
        }
    }

    private static string? Decode(string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 4096) return null;
        try { return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token)); }
        catch (FormatException) { return null; }
    }
    public async Task<bool> ActivateAsync(ResetAccountPassword command, CancellationToken ct)
    {
        if (command.Password is not { Length: >= 12 and <= 128 }) return false;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await ConfirmAsync(command.Email, command.Token, ct)) return false;
        var account = await users.FindByEmailAsync(command.Email!.Trim());
        if (account is null) return false;
        // The reset token never leaves this transaction. A rejected password rolls back confirmation.
        var reset = await users.GeneratePasswordResetTokenAsync(account);
        if (!(await users.ResetPasswordAsync(account, reset, command.Password)).Succeeded) return false;
        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<bool> ConfirmAsync(string? email, string? token, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(email) || email.Length > 254 || Decode(token) is not { } decoded) return false;
        var account = await users.FindByEmailAsync(email.Trim());
        return account is not null && !account.EmailConfirmed && (await users.ConfirmEmailAsync(account, decoded)).Succeeded;
    }
    public async Task<bool> ResetAsync(string? email, string? token, string? password, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(email) || email.Length > 254 || password is null || password.Length is < 12 or > 128 || Decode(token) is not { } decoded) return false;
        var account = await users.FindByEmailAsync(email.Trim());
        // ResetPassword also rotates SecurityStamp, invalidating tokens and every existing application cookie.
        return account is not null && account.EmailConfirmed && (await users.ResetPasswordAsync(account, decoded, password)).Succeeded;
    }
}
