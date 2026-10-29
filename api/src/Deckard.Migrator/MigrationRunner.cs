using DbUp;

namespace Deckard.Migrator;

public static class MigrationRunner
{
    /// <summary>
    /// Applies the embedded Scripts/NNNN_*.sql in order, one transaction per script.
    /// <paramref name="ensureDatabase"/> creates the database first (dev and tests only: in production
    /// the database already exists and the contained user has no access to master).
    /// </summary>
    public static void Run(string connectionString, bool ensureDatabase)
    {
        if (ensureDatabase)
        {
            EnsureDatabase.For.SqlDatabase(connectionString);
        }

        var result = DeployChanges.To
            .SqlDatabase(connectionString)
            .WithScriptsEmbeddedInAssembly(typeof(MigrationRunner).Assembly)
            .WithTransactionPerScript()
            .LogToConsole()
            .Build()
            .PerformUpgrade();

        if (!result.Successful)
        {
            throw new InvalidOperationException($"Migration failed at script {result.ErrorScript?.Name}.", result.Error);
        }
    }
}
