using System.Reflection;
using System.Xml.Linq;
using Xunit;

namespace DezignBaillies.ArchitectureTests.Common;

internal class Project
{
    public required string FilePath { get; set; }
    public required Assembly Assembly { get; set; }
    public IList<string> References { get; set; } = new List<string>();
}

internal class ArchitectureModel
{
    public IList<Project> Contracts { get; set; } = new List<Project>();
    public IList<Project> OtherDomainProjects { get; set; } = new List<Project>();
    public IList<Project> Domain { get; set; } = new List<Project>();
    public IList<Project> Interface { get; set; } = new List<Project>();
    public IList<Project> Infrastructure { get; set; } = new List<Project>();
    public IList<Project> Bootstrap { get; set; } = new List<Project>();
    public DependencyAssertions Dependencies { get; set; }

    public ArchitectureModel()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "DezignBaillies.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        var src = Path.Combine(root.FullName, "src");
        var manifest = Path.Combine(AppContext.BaseDirectory, "Architecture.projects");
        var outputs = File.ReadLines(manifest)
            .Select(line => line.Split('|'))
            .ToDictionary(parts => Path.GetFullPath(parts[0]), parts => parts[1], StringComparer.OrdinalIgnoreCase);

        foreach (var path in Directory.EnumerateFiles(src, "*.csproj", SearchOption.AllDirectories))
        {
            var segments = Path.GetRelativePath(src, path).Split(Path.DirectorySeparatorChar);
            if (segments.Any(part => part is "bin" or "obj"))
            {
                continue;
            }

            var group = segments[0] switch
            {
                "Domain" when segments[1] == "DezignBaillies.Contracts" => Contracts,
                "Domain" => OtherDomainProjects,
                "Interface" => Interface,
                "Infrastructure" => Infrastructure,
                "Bootstrap" => Bootstrap,
                _ => throw new InvalidOperationException($"Projet sans couche architecturale : {path}")
            };

            Assert.True(outputs.ContainsKey(path), $"Projet absent de la compilation : {path}");
            group.Add(new Project
            {
                FilePath = path,
                Assembly = Assembly.Load(outputs[path]),
                References = ReadReferences(path)
            });
        }

        Assert.Single(Contracts);
        Assert.Single(Bootstrap);
        Domain = Contracts.Concat(OtherDomainProjects).ToList();
        Dependencies = new DependencyAssertions(Domain.Concat(Interface).Concat(Infrastructure).Concat(Bootstrap).ToList());
    }

    private static IList<string> ReadReferences(string project)
    {
        var directory = Path.GetDirectoryName(project)!;
        return XDocument.Load(project).Descendants("ProjectReference")
            .Attributes("Include")
            .SelectMany(attribute => attribute.Value.Split(';', StringSplitOptions.RemoveEmptyEntries))
            .Select(path => Path.GetFullPath(path.Trim(), directory))
            .ToList();
    }
}
