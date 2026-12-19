namespace DezignBaillies.Contracts.Modules;

public interface IModuleInfo
{
    string Name { get; set; }
    string Version { get; set; }
    string Author { get; set; }
    string Description { get; set; }
    string FilePath { get; set; }
}
