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
        services.AddSingleton<ISettingsService, SettingsJson.SettingsService>();
        services.AddSingleton<ILogger, MiniFileLogger.Logger>();

        services.AddSingleton<ApplicationStorage>();
        services.AddSingleton<IApplicationStorage>(provider => provider.GetRequiredService<ApplicationStorage>());
        services.AddSingleton<IDatabaseRepository, DatabaseRepository>();

        var diagramsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DezignBaillies", "Diagrams");
        services.AddSingleton<IDiagramStorage>(new DiagramStorage(diagramsPath));
    }
}
