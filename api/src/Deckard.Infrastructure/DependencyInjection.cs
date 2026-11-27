using Deckard.Infrastructure.Data;
using Deckard.Infrastructure.Graph;
using Deckard.Infrastructure.Jobs;
using Deckard.Infrastructure.Notifications;
using Deckard.Infrastructure.Options;
using Microsoft.Extensions.DependencyInjection;

namespace Deckard.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddOptions<DatabaseOptions>()
            .BindConfiguration(DatabaseOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<EntraOptions>()
            .BindConfiguration(EntraOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        DapperSetup.Configure();
        services.AddSingleton<SqlConnectionFactory>();
        services.AddSqlResilience();
        services.AddSingleton<Db>();
        services.AddSingleton<PersonStore>();
        services.AddSingleton<AssetStore>();
        services.AddSingleton<AssetMovements>();
        services.AddSingleton<LicenseStore>();
        services.AddSingleton<LicenseGrants>();
        services.AddSingleton<AccessStore>();
        services.AddSingleton<AccessGrants>();
        services.AddSingleton<OffboardingStore>();
        services.AddSingleton<Offboardings>();
        services.AddSingleton<SyncRunStore>();
        services.AddSingleton<UserPreferenceStore>();
        services.AddSingleton<IEntraDirectoryReader, GraphEntraDirectoryReader>();
        services.AddSingleton<EntraSyncService>();
        services.AddSingleton<AlertStore>();
        services.AddSingleton<AlertEvaluator>();
        AlertRules.Register(services);

        services.AddOptions<RoutineOptions>()
            .BindConfiguration(RoutineOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<DailyRoutine>();
        services.AddSingleton<IDailyRoutineRunner>(provider => provider.GetRequiredService<DailyRoutine>());
        services.AddHostedService<DailyRoutineScheduler>();

        return services;
    }
}
