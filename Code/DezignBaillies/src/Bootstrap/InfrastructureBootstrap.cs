using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Persistence;
using DiagramFiles;
using Microsoft.Extensions.DependencyInjection;
using PersistenceSqlite;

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
        services.AddSingleton<IPerspectiveRepository, PerspectiveRepository>();
        services.AddSingleton<IFavoriteRepository, FavoriteRepository>();
        services.AddSingleton<IDisplayModelRepository, DisplayModelRepository>();
        services.AddSingleton<IDiagramStorage, DiagramStorage>();
        services.AddSingleton<IScriptStorage, ScriptStorage>();
    }
}
