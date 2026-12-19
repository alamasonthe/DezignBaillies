using ArchUnitNET.Loader;
using ArchUnitNET.xUnitV3;
using Xunit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace DezignBaillies.ArchitectureTests.Common;

internal class DependencyAssertions(IList<Project> projects)
{
    public void MayOnlyReference(IList<Project> sources, params IList<Project>[] allowedGroups)
    {
        var allowed = allowedGroups.SelectMany(group => group).ToList();
        var paths = allowed.Select(project => project.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var source in sources)
        {
            foreach (var reference in source.References)
            {
                Assert.True(paths.Contains(reference),
                    $"Référence interdite : {source.FilePath} -> {reference}");
            }
        }

        CheckCompiledDependencies(sources, projects.Except(allowed).ToList());
    }

    private void CheckCompiledDependencies(IList<Project> sources, IList<Project> forbidden)
    {
        var architecture = new ArchLoader()
            .LoadAssemblies(projects.Select(project => project.Assembly).ToArray())
            .Build();

        foreach (var source in sources)
        {
            var types = Types().That().ResideInAssembly(source.Assembly);
            foreach (var target in forbidden.Except([source]))
            {
                var targets = Types().That().ResideInAssembly(target.Assembly);
                types.Should().NotDependOnAny(targets).Check(architecture);
            }
        }
    }
}
