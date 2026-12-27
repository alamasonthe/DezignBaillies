using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.ModuleFeatures.Shared;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.ModuleFeatures.Shared;

public class ModuleSettingsService(ICatalogService catalog, ISettingsService settings) : IModuleSettingsService
{
    public Task<string?> GetSettingAsync(IModule module, string key)
        => settings.GetSetting(module.Info.Name, key);

    public Task<bool> SaveSettingAsync(IModule module, string key, string value)
        => settings.SaveSetting(module.Info.Name, key, value);

    public object? GetSettingsPage(IModule module, InterfaceTypeEnum interfaceType)
        => catalog.ResolvePage<ISettingsPage>(module, interfaceType)?.GetSettingsPage();
}
