using Xunit;

namespace TournamentManager.Tests;

/// <summary>
/// Pruebas contra PostgreSQL real. Sin RUN_POSTGRES_INTEGRATION=true se reportan como omitidas,
/// nunca como aprobadas, para que un resultado verde no oculte que no se ejecutaron.
/// </summary>
internal static class PostgresIntegration
{
    public const string SkipReason = "Requiere PostgreSQL: configurar RUN_POSTGRES_INTEGRATION=true y ConnectionStrings__TournamentDb.";
    public static bool Enabled => Environment.GetEnvironmentVariable("RUN_POSTGRES_INTEGRATION") == "true";
}

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute() { if (!PostgresIntegration.Enabled) Skip = PostgresIntegration.SkipReason; }
}

public sealed class PostgresTheoryAttribute : TheoryAttribute
{
    public PostgresTheoryAttribute() { if (!PostgresIntegration.Enabled) Skip = PostgresIntegration.SkipReason; }
}
