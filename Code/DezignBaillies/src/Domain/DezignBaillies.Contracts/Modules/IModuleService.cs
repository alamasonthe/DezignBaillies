namespace DezignBaillies.Contracts.Modules;

public interface IModuleService
{
    IList<string> GetModuleInfoPaths(string root);
    Task<IModuleInfo> LoadModuleInfoAsync(string path);
    Task SaveModuleInfoAsync(IModuleInfo module, string path);
}
