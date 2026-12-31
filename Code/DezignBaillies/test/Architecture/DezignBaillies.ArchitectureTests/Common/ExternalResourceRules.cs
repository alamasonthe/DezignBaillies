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

    internal static void ForbidDependencies(string resource, string[] namespaces, params System.Type[] types) =>
        ForbidDependencies(new ArchitectureModel().Domain, resource, namespaces, types);

    internal static void ForbidDependencies(IList<Project> projects, string resource, string[] namespaces, params System.Type[] types)
    {
        var architecture = new ArchLoader()
            .LoadAssemblies(projects.Select(project => project.Assembly).ToArray())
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

    // Each name is exact: "System" does not allow "System.Windows".
    private static HashSet<string> ApprovedDomainNamespaces { get; set; } = new(StringComparer.Ordinal)
    {
        "System",
        "System.Collections",
        "System.Collections.Generic",
        "System.Globalization",
        "System.Linq",
        "System.Text",
        "System.Text.RegularExpressions",
        "System.Threading",
        "System.Threading.Tasks"
    };

    private static HashSet<string> ApprovedDomainTypes { get; set; } = new(StringComparer.Ordinal)
    {
        "System.Reflection.MemberInfo"
    };

    // The compiler adds these types to the code of the domain.
    private static HashSet<string> CompilerTypes { get; set; } = new(StringComparer.Ordinal)
    {
        "System.CodeDom.Compiler.GeneratedCodeAttribute",
        "System.Diagnostics.DebuggerBrowsableAttribute",
        "System.Diagnostics.DebuggerBrowsableState",
        "System.Diagnostics.DebuggerDisplayAttribute",
        "System.Diagnostics.DebuggerHiddenAttribute",
        "System.Diagnostics.DebuggerStepThroughAttribute",
        "System.Runtime.InteropServices.CollectionsMarshal"
    };

    internal static void CheckNamespaces()
    {
        var assemblies = new ArchitectureModel().Domain.Select(project => project.Assembly).ToArray();
        var domainTypes = assemblies.SelectMany(assembly => assembly.GetTypes()).Select(type => type.FullName).ToHashSet(StringComparer.Ordinal);

        bool IsAllowed(string name)
        {
            var type = name.Split('+', '/')[0];
            var space = type.Contains('.') ? type[..type.LastIndexOf('.')] : "";
            return domainTypes.Contains(type) || ApprovedDomainNamespaces.Contains(space) || ApprovedDomainTypes.Contains(type)
                || CompilerTypes.Contains(type) || space == "System.Runtime.CompilerServices";
        }

        // The generator of the regular expressions writes its classes in this namespace of the domain.
        var types = new ArchLoader().LoadAssemblies(assemblies).Build().Types
            .Where(type => domainTypes.Contains(type.FullName.Split('+', '/')[0]))
            .Where(type => !type.FullName.StartsWith("System.Text.RegularExpressions.Generated.", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(types);
        var violations = types
            .SelectMany(type => type.Dependencies
                // The T of a generic method is not a type.
                .Where(dependency => dependency.Target is not ArchUnitNET.Domain.GenericParameter && !IsAllowed(dependency.Target.FullName))
                .Select(dependency => $"{type.FullName} -> {dependency.Target.FullName}"))
            .Distinct().Order().ToList();

        Assert.True(violations.Count == 0,
            $"Types outside the approved namespaces:{Environment.NewLine}{string.Join(Environment.NewLine, violations)}");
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
