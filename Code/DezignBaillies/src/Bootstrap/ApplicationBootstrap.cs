using Microsoft.Extensions.DependencyInjection;
using DezignBaillies.Contracts.Interfaces;
using CrossCutting = DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Application.Entities;
using DezignBaillies.Application.Services;

namespace Bootstrap
{
    public static class ApplicationBootstrap
    {
        public static Task<IServiceCollection> Initialize(this IServiceCollection services)
        {
            services.AddSingleton<IEntityFactory, EntityFactory>();

            services.AddSingleton<CrossCutting.ISettingsService, SettingsJson.SettingsService>();
            services.AddSingleton<ISettingsService, SettingsService>();

            return Task.FromResult(services);
        }
    }
}
