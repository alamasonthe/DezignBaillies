using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Architecture;

/// <summary>Finds the looks that C# code defines: a style or a template made in code, or a look property set on a WPF element.</summary>
/// <remarks>The code may choose a style by its key, and read a look. A property of another object, for example a color of AvalonEdit, is not a look.</remarks>
internal class CodeLooks
{
    private static HashSet<string> StyleTypes { get; set; } =
        ["Style", "Setter", "ControlTemplate", "DataTemplate", "FrameworkElementFactory", "XamlReader"];

    private ISet<string> LookProperties { get; set; }
    private CSharpCompilation Compilation { get; set; }

    internal CodeLooks(IList<string> files, ISet<string> lookProperties)
    {
        LookProperties = lookProperties;
        var runtime = new DirectoryInfo(Path.GetDirectoryName(typeof(object).Assembly.Location)!);
        var desktop = Path.Combine(runtime.Parent!.Parent!.FullName, "Microsoft.WindowsDesktop.App");
        var libraries = new[] { AppContext.BaseDirectory, runtime.FullName, Directory.GetDirectories(desktop, $"{Environment.Version.Major}.*").Order(StringComparer.Ordinal).Last() }
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.dll"))
            .DistinctBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Select(file => MetadataReference.CreateFromFile(file));
        Compilation = CSharpCompilation.Create("Looks", files.Select(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: file)), libraries);
    }

    /// <summary>The styles give the look, so only the theme may set it. Even the theme does not make a style in code.</summary>
    internal IEnumerable<(int Line, string Text)> Find(string file, bool isTheme)
    {
        var tree = Compilation.SyntaxTrees.Single(tree => tree.FilePath == file);
        var model = Compilation.GetSemanticModel(tree);
        return tree.GetRoot().DescendantNodes().Where(node => CreatesStyle(node, model) || (!isTheme && SetsLook(node, model)))
            .Select(node => (node.GetLocation().GetLineSpan().StartLinePosition.Line + 1, node.ToString().Split('\n')[0].Trim()));
    }

    private static bool CreatesStyle(SyntaxNode node, SemanticModel model) => node switch
    {
        ObjectCreationExpressionSyntax creation => StyleTypes.Contains(GetName(creation.Type)),
        ImplicitObjectCreationExpressionSyntax creation => StyleTypes.Contains(model.GetTypeInfo(creation).Type?.Name ?? ""),
        MemberAccessExpressionSyntax access => GetName(access.Expression) == "XamlReader",
        BaseTypeSyntax type => StyleTypes.Contains(GetName(type.Type)),
        _ => false
    };

    private bool SetsLook(SyntaxNode node, SemanticModel model) => node switch
    {
        // button.Background = ..., or new Button { Background = ... }
        AssignmentExpressionSyntax assignment => IsLook(GetName(assignment.Left)) && IsOfElement(model.GetSymbolInfo(assignment.Left).Symbol),
        // SetValue, SetResourceReference, SetBinding, BeginAnimation..., or TextElement.SetForeground
        InvocationExpressionSyntax call => IsSetter(GetName(call.Expression))
            || (call.ArgumentList.Arguments.Count > 1 && IsLookProperty(GetName(call.ArgumentList.Arguments[0].Expression))),
        _ => false
    };

    private bool IsLook(string property) => LookProperties.Contains(property) || Regex.IsMatch(property, "^(Fill|Stroke|[A-Z][A-Za-z]*Brush)$");

    private bool IsSetter(string method) => method.StartsWith("Set", StringComparison.Ordinal) && IsLook(method[3..]);

    private bool IsLookProperty(string name) => name.EndsWith("Property", StringComparison.Ordinal) && IsLook(name[..^"Property".Length]);

    // An unknown object, for example an element with a name in the XAML, counts as an element.
    private static bool IsOfElement(ISymbol? property)
    {
        if (property is null)
            return true;

        for (var type = property.ContainingType; type is not null; type = type.BaseType)
        {
            if (type.ToDisplayString() == "System.Windows.DependencyObject")
                return true;
        }
        return false;
    }

    private static string GetName(SyntaxNode node) => node switch
    {
        NullableTypeSyntax type => GetName(type.ElementType),
        MemberAccessExpressionSyntax access => access.Name.Identifier.Text,
        MemberBindingExpressionSyntax access => access.Name.Identifier.Text,
        QualifiedNameSyntax name => name.Right.Identifier.Text,
        SimpleNameSyntax name => name.Identifier.Text,
        _ => ""
    };
}
