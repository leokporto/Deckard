using Deckard.Infrastructure.Data;
using Deckard.Migrator;
using Microsoft.Extensions.Configuration;

var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
var isDevelopment = string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase);

var configuration = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: true)
    .AddUserSecrets(typeof(MigrationRunner).Assembly, optional: true)
    .AddEnvironmentVariables()
    .Build();

var connectionString = configuration["Deckard:Database:ConnectionString"];
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Missing required setting Deckard:Database:ConnectionString.");
    return 1;
}

try
{
    // In production the VM may be restarting together with the host; wait for it before running DbUp.
    // In development the database may not exist yet, so DbUp creates it instead.
    if (!isDevelopment)
    {
        await DatabaseStartup.WaitForDatabaseAsync(connectionString, Console.WriteLine, CancellationToken.None);
    }

    MigrationRunner.Run(connectionString, ensureDatabase: isDevelopment);
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"Migration failed: {exception}");
    return 1;
}
