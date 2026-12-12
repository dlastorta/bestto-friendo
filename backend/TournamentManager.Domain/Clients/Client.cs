namespace TournamentManager.Domain.Clients;

public sealed class Client
{
    public static readonly Guid InitialId = Guid.Parse("c77f81d4-a54a-49cd-8cd3-cbe1b8c59901");
    private readonly List<ModuleChange> changes = [];
    private Client() { }
    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public string Origin { get; private set; } = "";
    public string Host { get; private set; } = "";
    public string ConnectionKey { get; private set; } = "";
    public string DatabaseName { get; private set; } = "";
    public bool FinanceEnabled { get; private set; }
    public bool ThirdTimeEnabled { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyCollection<ModuleChange> Changes => changes.AsReadOnly();

    public static Client Create(string? name, string? origin, string? connectionKey)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length is < 2 or > 120)
            throw new ClientRuleException("El nombre debe tener entre 2 y 120 caracteres.");
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
            !string.IsNullOrEmpty(uri.UserInfo) || uri.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) ||
            uri.Scheme is not ("https" or "http") || uri.IdnHost.Length > 253 ||
            uri.GetLeftPart(UriPartial.Authority).Length > 300)
            throw new ClientRuleException("Definí un origen HTTP/HTTPS sin ruta ni credenciales.");
        if (string.IsNullOrWhiteSpace(connectionKey) || connectionKey.Length > 80 ||
            connectionKey.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
            throw new ClientRuleException("La conexión debe ser una clave configurada por el operador.");
        return new Client { Id = Guid.NewGuid(), Name = name.Trim(), Origin = uri.GetLeftPart(UriPartial.Authority),
            Host = uri.IdnHost.ToLowerInvariant(), ConnectionKey = connectionKey };
    }

    public void SetFinance(bool enabled, int expectedVersion, Guid actor, DateTimeOffset now)
    {
        if (expectedVersion != Version) throw new ClientConflictException("El cliente cambió. Recargá antes de guardar.");
        if (actor == Guid.Empty) throw new ClientRuleException("Falta el actor de la habilitación.");
        if (FinanceEnabled == enabled) return;
        Version++;
        FinanceEnabled = enabled;
        changes.Add(new ModuleChange(Id, Version, enabled, actor, now));
    }
    public void AssignDatabase(string name)
    {
        if (DatabaseName.Length != 0 || string.IsNullOrWhiteSpace(name) || name.Length > 63)
            throw new ClientRuleException("La base debe asignarse una sola vez, con un nombre válido.");
        DatabaseName = name.ToLowerInvariant();
    }

    public void SetThirdTime(bool enabled, int expectedVersion, Guid actor, DateTimeOffset now)
    {
        if (expectedVersion != Version) throw new ClientConflictException("El cliente cambió. Recargá antes de guardar.");
        if (actor == Guid.Empty) throw new ClientRuleException("Falta el actor de la habilitación.");
        if (ThirdTimeEnabled == enabled) return;
        Version++;
        ThirdTimeEnabled = enabled;
        changes.Add(new ModuleChange(Id, Version, enabled, actor, now, "ThirdTime"));
    }
}

public sealed record ModuleChange(Guid ClientId, int Version, bool Enabled, Guid ActorAccountId, DateTimeOffset At, string Module = "Finance");
public sealed class ClientRuleException(string message) : Exception(message);
public sealed class ClientConflictException(string message) : Exception(message);
