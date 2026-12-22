namespace TournamentManager.Application.Features.Identity;

public sealed record EmailRequest(string? Email);
public sealed record EmailToken(string? Email, string? Token);
public sealed record ResetAccountPassword(string? Email, string? Token, string? Password);
public sealed record AccountMethods(bool HasPassword, bool HasGoogle);

public interface IAccountEmail
{
    Task SendAsync(string email, string subject, string body, CancellationToken ct);
}

public interface IAccountRecovery
{
    Task RequestAsync(string? email, bool reset, CancellationToken ct);
    Task<bool> ActivateAsync(ResetAccountPassword command, CancellationToken ct);
    Task<bool> ConfirmAsync(string? email, string? token, CancellationToken ct);
    Task<bool> ResetAsync(string? email, string? token, string? password, CancellationToken ct);
}

// Google identities come exclusively from the validated server-side OAuth ticket, never from a request body.
public interface IExternalAccounts
{
    Task<AuthenticatedAccount?> GoogleAsync(string subject, string email, bool verified, string? displayName, Guid? linkAccountId, CancellationToken ct);
    Task<AccountMethods?> MethodsAsync(Guid accountId, CancellationToken ct);
    Task<bool> UnlinkGoogleAsync(Guid accountId, CancellationToken ct);
}
