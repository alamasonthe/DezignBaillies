using DezignBaillies.Application.DbSchema;
using DezignBaillies.Contracts.DbSchema;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap;

internal static class ApplicationBootstrap
{
    internal static void InitializeApplication(this IServiceCollection services)
    {
        services.AddSingleton<IEntityFactory, EntityFactory>();
    }
}
