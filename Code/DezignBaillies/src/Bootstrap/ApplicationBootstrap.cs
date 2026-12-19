using DezignBaillies.Application.DbSchema;
using DezignBaillies.Application.Services;
using DezignBaillies.Contracts.DbSchema;
using DezignBaillies.Contracts.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap;

internal static class ApplicationBootstrap
{
    internal static void InitializeApplication(this IServiceCollection services)
    {
        services.AddSingleton<IEntityFactory, EntityFactory>();
        services.AddSingleton<ISettingsService, SettingsService>();
    }
}
