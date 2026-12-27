using System.Xml.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Architecture;

[Trait("Nature", "Architecture")]
public class SolutionTests
{
    [Fact]
    public void SOL_001_ProjectsMustNotDeclareStructs()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "DezignBaillies.slnx")))
            root = root.Parent;

        Assert.NotNull(root);
        var solution = XDocument.Load(Path.Combine(root.FullName, "DezignBaillies.slnx"));
        var projects = solution.Descendants("Project").Select(project => project.Attribute("Path")!.Value);
        Assert.NotEmpty(projects);

        var violations = new List<string>();
        foreach (var project in projects)
        {
            var directory = Path.GetDirectoryName(Path.Combine(root.FullName, project))!;
            foreach (var file in Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories))
            {
                var parts = Path.GetRelativePath(directory, file).Split(Path.DirectorySeparatorChar);
                if (parts.Any(part => part is "bin" or "obj"))
                    continue;

                var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file));
                foreach (var node in tree.GetRoot().DescendantNodes())
                {
                    if (node.Kind() is SyntaxKind.StructDeclaration or SyntaxKind.RecordStructDeclaration)
                    {
                        var line = node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        violations.Add($"{Path.GetRelativePath(root.FullName, file)}({line})");
                    }
                }
            }
        }

        Assert.True(violations.Count == 0, "Struct declarations are forbidden.\n" + string.Join("\n", violations));
    }
}
