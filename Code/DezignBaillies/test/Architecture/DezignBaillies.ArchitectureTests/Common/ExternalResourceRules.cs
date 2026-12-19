using System.Text.Json;
using ArchUnitNET.Loader;
using Xunit;

namespace DezignBaillies.ArchitectureTests.Common;

internal static class ExternalResourceRules
{
    private static HashSet<string> ApprovedDomainNuGetPackageIds { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        "SonarAnalyzer.CSharp"
    };

    internal static void ForbidDependencies(string resource, string[] namespaces, params System.Type[] types)
    {
        var domain = new ArchitectureModel().Domain;
        var architecture = new ArchLoader()
            .LoadAssemblies(domain.Select(project => project.Assembly).ToArray())
            .Build();
        var forbidden = types.Select(type => type.FullName).ToHashSet(StringComparer.Ordinal);

        bool IsForbidden(string name) =>
            forbidden.Contains(name) ||
            namespaces.Any(prefix => name.StartsWith(prefix + ".", StringComparison.Ordinal));

        var violations = architecture.Types
            .SelectMany(type => type.Dependencies
                .Where(dependency => IsForbidden(dependency.Target.FullName))
                .Select(dependency => $"{type.FullName} -> {dependency.Target.FullName}"))
            .Distinct().Order().ToList();

        Assert.True(violations.Count == 0,
            $"Forbidden {resource} dependencies:{Environment.NewLine}{string.Join(Environment.NewLine, violations)}");
    }

    internal static void CheckPackages()
    {
        var violations = new List<string>();
        foreach (var project in new ArchitectureModel().Domain)
        {
            // Restored libraries include packages inherited from build props and transitive dependencies.
            var path = Path.Combine(Path.GetDirectoryName(project.FilePath)!, "obj", "project.assets.json");
            using var assets = JsonDocument.Parse(File.ReadAllBytes(path));
            foreach (var library in assets.RootElement.GetProperty("libraries").EnumerateObject())
            {
                if (library.Value.GetProperty("type").GetString() == "package" &&
                    !ApprovedDomainNuGetPackageIds.Contains(library.Name.Split('/')[0]))
                    violations.Add($"{Path.GetFileName(project.FilePath)} -> {library.Name}");
            }
        }

        Assert.True(violations.Count == 0,
            $"Unapproved NuGet packages:{Environment.NewLine}{string.Join(Environment.NewLine, violations)}");
    }
}
