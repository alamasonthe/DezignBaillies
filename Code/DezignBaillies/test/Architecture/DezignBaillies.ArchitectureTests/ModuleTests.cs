using System.Xml.Linq;
using System.Reflection;
using DezignBaillies.ArchitectureTests.Common;
using Xunit;

namespace Architecture;

[Trait("Nature", "Architecture")]
public class ModuleTests
{
    private static HashSet<string> ApprovedSharedModuleLibraries { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        "WinRT.Runtime"
    };

    [Fact]
    public void OnlyApprovedLibrariesAreSharedInAdditionToContracts()
    {
        var provider = new ArchitectureModel().Infrastructure.Single(project => project.Assembly.GetName().Name == "ModuleProvider");
        var names = provider.Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "SharedModuleLibraries").Value!
            .Split(';', StringSplitOptions.RemoveEmptyEntries);

        Assert.True(ApprovedSharedModuleLibraries.SetEquals(names),
            $"Expected shared libraries: {string.Join(", ", ApprovedSharedModuleLibraries)}. Found: {string.Join(", ", names)}.");
    }

    [Fact]
    public void ModulesReferenceOnlyContractsAndTheirOwnProjects()
    {
        var model = new ArchitectureModel();
        var contracts = Assert.Single(model.Contracts).FilePath;
        var root = Path.GetFullPath("../../../modules", Path.GetDirectoryName(contracts)!);
        var projects = FindFiles(root, "*.csproj");
        Assert.NotEmpty(projects);
        foreach (var project in projects)
        {
            var module = Path.GetRelativePath(root, project).Split(Path.DirectorySeparatorChar)[0];
            var folder = Path.Combine(root, module) + Path.DirectorySeparatorChar;
            foreach (var reference in XDocument.Load(project).Descendants("ProjectReference").Attributes("Include"))
            {
                var target = Path.GetFullPath(reference.Value, Path.GetDirectoryName(project)!);
                Assert.True(target == contracts || target.StartsWith(folder, StringComparison.OrdinalIgnoreCase),
                    $"Unexpected module reference: {project} -> {target}");
            }
        }
    }

    [Fact]
    public void ProjectsWithoutInterfaceDoNotReferenceWpfProjects()
    {
        var contracts = Assert.Single(new ArchitectureModel().Contracts).FilePath;
        var root = Path.GetFullPath("../../../modules", Path.GetDirectoryName(contracts)!);
        var projects = FindFiles(root, "*.csproj").Where(path => !UsesWpf(path)).ToList();
        Assert.NotEmpty(projects);
        foreach (var project in projects)
        {
            foreach (var reference in XDocument.Load(project).Descendants("ProjectReference").Attributes("Include"))
            {
                var target = Path.GetFullPath(reference.Value, Path.GetDirectoryName(project)!);
                Assert.False(UsesWpf(target), $"The analysis must stay independent of WPF: {project} -> {target}");
            }
        }
    }

    [Fact]
    public void WpfProjectsOfModulesDoNotDefineOrSerializeSettings()
    {
        var contracts = Assert.Single(new ArchitectureModel().Contracts).FilePath;
        var root = Path.GetFullPath("../../../modules", Path.GetDirectoryName(contracts)!);
        var projects = FindFiles(root, "*.csproj")
            .Where(UsesWpf)
            .ToList();
        Assert.NotEmpty(projects);
        foreach (var file in projects.SelectMany(project => FindFiles(Path.GetDirectoryName(project)!, "*.cs")))
        {
            Assert.False(file.EndsWith("Settings.cs"), $"Settings belong to the analysis project: {file}");
            Assert.DoesNotContain("System.Text.Json", File.ReadAllText(file));
        }
    }

    private static bool UsesWpf(string project)
    {
        return XDocument.Load(project).Descendants("UseWPF").Any(element => element.Value == "true");
    }

    private static IList<string> FindFiles(string root, string pattern)
    {
        return Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar)
                .Any(part => part is "bin" or "obj"))
            .ToList();
    }
}
