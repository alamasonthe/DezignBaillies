using DezignBaillies.Contracts.Modules;
using ModuleProvider;
using DezignBaillies.Contracts.CrossCutting;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap;

internal static class InfrastructureBootstrap
{
    internal static IModuleProvider InitializeInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<ISettingsService, SettingsJson.SettingsService>();

        var modules = new FileModuleProvider(Path.Combine(AppContext.BaseDirectory, "Modules"));
        services.AddSingleton<IModuleProvider>(modules);
        return modules;
    }
}
