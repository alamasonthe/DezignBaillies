using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

internal class FileModuleSource(
    ModuleManifest manifest,
    Func<ContributionTypeEnum, IContributionInfo, Type, IContribution> createContribution) : IModuleSource
{
    public ModuleTypeEnum Type { get; set; } = manifest.Type;
    public IModuleInfo Info { get; set; } = manifest;

    public IList<IContribution> LoadContributions()
    {
        var directory = Path.GetDirectoryName(manifest.FilePath)!;
        var mainPath = AssemblyPath(directory, manifest.Assembly);
        var active = manifest.Contributions.Where(item => item.Active)
            .Select(item => (Item: item, Path: item.Assembly == null ? mainPath : AssemblyPath(directory, item.Assembly)))
            .ToList();
        var context = new AssemblyContextLoader(active.Select(entry => entry.Path).Prepend(mainPath));
        try
        {
            var contributions = new List<IContribution>();
            foreach (var (item, path) in active)
            {
                var assembly = context.LoadFromAssemblyPath(path);
                var implementation = assembly.GetType(item.ClassName, throwOnError: true)!;
                contributions.Add(createContribution(item.Type, item, implementation));
            }
            return contributions;
        }
        catch
        {
            context.Unload();
            throw;
        }
    }

    private static string AssemblyPath(string directory, string file)
    {
        if (string.IsNullOrWhiteSpace(file) || Path.GetFileName(file) != file ||
            !file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Invalid module assembly name '{file}'.");

        var path = Path.Combine(directory, file);
        if (!File.Exists(path))
            throw new FileNotFoundException($"Module assembly '{file}' was not found.", path);
        return path;
    }
}
