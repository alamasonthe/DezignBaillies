namespace DezignBaillies.Contracts.Modules;

public interface IModuleProvider
{
    Task<IList<IModuleInfo>> GetModuleInfosAsync();

    // Task<IList<IModuleManifest>> GetModuleManifestsAsync();
}
