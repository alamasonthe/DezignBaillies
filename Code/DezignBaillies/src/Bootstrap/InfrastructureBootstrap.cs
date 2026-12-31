using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Export;
using DezignBaillies.Contracts.Persistence;
using ExportToFile;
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
        services.AddSingleton<ITextProtection, TextProtectionDpapi.TextProtection>();

        services.AddSingleton<ApplicationStorage>();
        services.AddSingleton<IApplicationStorage>(provider => provider.GetRequiredService<ApplicationStorage>());
        services.AddSingleton<IDatabaseStorage, DatabaseStorage>();
        services.AddSingleton<IDatabaseStructureStorage, DatabaseStructureStorage>();
        services.AddSingleton<IPerspectiveStorage, PerspectiveStorage>();
        services.AddSingleton<IFavoriteStorage, FavoriteStorage>();
        services.AddSingleton<IDisplayModelStorage, DisplayModelStorage>();
        services.AddSingleton<ITextFileStorage, TextFileStorage>();
        services.AddSingleton<IPathService, PathService>();
        services.AddSingleton<IExportService, ExportService>();
    }
}
