using Microsoft.Extensions.DependencyInjection;
using DezignBaillies.Contracts.Interfaces;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Application.Entities;

namespace Bootstrap
{
    public static class ApplicationBootstrap
    {
        public static Task<IServiceCollection> Initialize(this IServiceCollection services)
        {
            services.AddSingleton<IEntityFactory, EntityFactory>();

            ISettingsService settingsService = new SettingsJson.SettingsService();
            services.AddSingleton(settingsService);

            return Task.FromResult(services);
        }
    }
}
