namespace TournamentManager.Application.Features.Identity;

public sealed class BetaInvitations(string? owner, string? organizers, string? origin)
{
    public bool CustomDomain => origin == "https://besttofriendo.com";
    private readonly string[] addresses = (organizers ?? "").Split(',',
        StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    public string? Recipient(string? email)
    {
        var value = email?.Trim();
        if (string.IsNullOrEmpty(value) || value.Length > 254 || value.Any(c => c > 127 || char.IsControl(c))
            || !System.Net.Mail.MailAddress.TryCreate(value, out var parsed) || parsed.Address != value) return null;
        if (value.Equals(owner?.Trim(), StringComparison.OrdinalIgnoreCase)) return owner!.Trim();
        return CustomDomain ? addresses.FirstOrDefault(a => value.Equals(a, StringComparison.OrdinalIgnoreCase)) : null;
    }

    public bool IsInvitedOrganizer(string? email) =>
        Recipient(email) is { } address && !address.Equals(owner?.Trim(), StringComparison.OrdinalIgnoreCase);
}
