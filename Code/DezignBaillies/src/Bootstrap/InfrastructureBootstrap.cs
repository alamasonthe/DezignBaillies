using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Persistence;
using Microsoft.Extensions.DependencyInjection;
using PersistenceSqlite;
using TextFiles;

namespace Bootstrap;

internal static class InfrastructureBootstrap
{
    internal static void InitializeInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<ISettingsStorage, SettingsJson.JsonSettingsStorage>();
        services.AddSingleton<ILogger, MiniFileLogger.Logger>();
        services.AddSingleton<ITextProtection, TextProtectionWindows.TextProtection>();

        services.AddSingleton<ApplicationStorage>();
        services.AddSingleton<IApplicationStorage>(provider => provider.GetRequiredService<ApplicationStorage>());
        services.AddSingleton<IDatabaseRepository, DatabaseRepository>();
        services.AddSingleton<IDatabaseStructureRepository, DatabaseStructureRepository>();
        services.AddSingleton<IPerspectiveRepository, PerspectiveRepository>();
        services.AddSingleton<IFavoriteRepository, FavoriteRepository>();
        services.AddSingleton<IDisplayModelRepository, DisplayModelRepository>();
        services.AddSingleton<ITextFileStorage, TextFileStorage>();
    }
}
