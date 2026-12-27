using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Contracts.ModuleFeatures.Shared;

public interface IModuleSettingsService
{
    Task<string?> GetSettingAsync(IModule module, string key);
    Task<bool> SaveSettingAsync(IModule module, string key, string value);
    object? GetSettingsPage(IModule module, InterfaceTypeEnum interfaceType);
}
