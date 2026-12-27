using System.IO;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Adapters;

public class ModulesAdapter(/* IModuleProvider provider, */ IFeatureCatalog catalog)
{
    public async Task<IList<ModuleItemAdapter>> LoadAsync()
    {
        return new List<ModuleItemAdapter>();
        /*
        var rejected = new List<string>();
        var sources = await provider.GetModulesAsync(rejected);
        var loaded = catalog.Modules.Select(module => Path.GetFullPath(module.Info.FilePath))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var items = sources.Select(source => new ModuleItemAdapter
        {
            Name = source.Info.Name,
            Type = source.Type.ToString(),
            Version = source.Info.Version,
            Author = source.Info.Author,
            Description = source.Info.Description,
            FilePath = source.Info.FilePath
        }).Concat(rejected.Select(path => new ModuleItemAdapter
        {
            Name = Directory.GetParent(path)?.Name ?? "Unknown module",
            FilePath = path,
            Description = "The module manifest is invalid or could not be read."
        })).OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToList();

        foreach (var item in items)
            item.IsLoaded = loaded.Contains(Path.GetFullPath(item.FilePath));
        return items;
        */
    }
}
