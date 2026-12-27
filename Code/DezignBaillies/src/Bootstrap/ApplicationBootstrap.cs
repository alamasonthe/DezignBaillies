using DezignBaillies.Application;
using DezignBaillies.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap;

internal static class ApplicationBootstrap
{
    internal static void InitializeApplication(this IServiceCollection services)
    {
        services.AddSingleton<IEntityFactory, EntityFactory>();
    }
}
