using System.Text.Json.Serialization;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

public class ModuleInfo : IModuleSource
{
    [JsonRequired]
    public ModuleTypeEnum Type { get; set; }
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public string FilePath { get; set; } = "module.json";
    public string Assembly { get; set; } = "";
    public IList<IContributionInfo> Contributions { get; set; } = [];

    private AssemblyContextLoader? _context;

    public Type LoadContribution(IContributionInfo contribution)
    {
        var directory = Path.GetDirectoryName(FilePath)!;
        var mainPath = AssemblyPath(directory, Assembly);
        var path = contribution.Assembly == null ? mainPath : AssemblyPath(directory, contribution.Assembly);
        _context ??= new AssemblyContextLoader(mainPath);
        var assembly = _context.LoadFromAssemblyPath(path);
        return assembly.GetType(contribution.ClassName, throwOnError: true)!;
    }

    private static string AssemblyPath(string directory, string file)
    {
        if (string.IsNullOrWhiteSpace(file) || Path.GetFileName(file) != file ||
            !file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Invalid module assembly name '{file}'.");

        var path = Path.Combine(directory, file);
        if (!File.Exists(path))
            throw new FileNotFoundException($"Module assembly '{file}' was not found.");
        return path;
    }
}

public class ContributionInfo : IContributionInfo
{
    public string Label { get; set; } = "";
    public string Description { get; set; } = "";
    public string InterfaceType { get; set; } = "";
    public string? Assembly { get; set; }
    public string ClassName { get; set; } = "";
    public bool Active { get; set; }
}
