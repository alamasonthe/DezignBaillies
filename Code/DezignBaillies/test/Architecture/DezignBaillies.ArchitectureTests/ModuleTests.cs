using System.Xml.Linq;
using DezignBaillies.ArchitectureTests.Common;
using Xunit;

namespace Architecture;

[Trait("Nature", "Architecture")]
public class ModuleTests
{
    [Fact]
    public void ModulesReferenceOnlyContractsAndTheirOwnProjects()
    {
        var model = new ArchitectureModel();
        var contracts = Assert.Single(model.Contracts).FilePath;
        var root = Path.GetFullPath("../../../modules", Path.GetDirectoryName(contracts)!);
        var projects = Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar)
                .Any(part => part is "bin" or "obj"))
            .ToList();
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
}
