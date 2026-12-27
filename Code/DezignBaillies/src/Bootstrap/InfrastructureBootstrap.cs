using DezignBaillies.Contracts.CrossCutting;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap;

internal static class InfrastructureBootstrap
{
    internal static void InitializeInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<ISettingsService, SettingsJson.SettingsService>();
        services.AddSingleton<DezignBaillies.Contracts.CrossCutting.ILogger, MiniFileLogger.Logger>();
    }
}
