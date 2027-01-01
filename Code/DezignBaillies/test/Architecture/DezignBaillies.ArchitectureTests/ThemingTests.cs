using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using DezignBaillies.ArchitectureTests.Common;
using Xunit;

namespace Architecture;

/// <summary>The look of the application is defined in Theming only. The pages choose it by its name.</summary>
[Trait("Nature", "Architecture")]
public class ThemingTests
{
    private static HashSet<string> LookProperties { get; set; } =
    [
        "FontFamily", "FontSize", "FontWeight", "Foreground", "Background", "BorderBrush", "BorderThickness", "CornerRadius", "Padding", "Opacity"
    ];

    private static HashSet<string> LookElements { get; set; } = ["Style", "ControlTemplate"];

    private static ArchitectureModel Model { get; set; } = new();

    private static string Application { get; set; } =
        Path.GetDirectoryName(Model.Interface.Single(project => Path.GetFileName(project.FilePath) == "DezignBaillies.csproj").FilePath)!;

    private static string Root { get; set; } = Path.GetFullPath(Path.Combine(Application, "..", "..", ".."));

    private static string Modules { get; set; } = Path.Combine(Root, "modules");

    private static string StyleFolder { get; set; } = Path.Combine(Application, "Theming", "Styles");

    private static string Refusal { get; set; } =
        "Use an existing style of Theming/Styles. The answer to a new style is no: stop, and ask François. Only he can change StyleCatalog.";

    [Fact]
    public void INT_011_PagesDoNotDefineTheLook()
    {
        // The pages of the application, App.xaml and the pages of the modules.
        var files = GetFiles(Path.GetDirectoryName(Application)!).Concat(GetFiles(Modules)).Where(file => !IsIn(file, StyleFolder)).ToList();
        Assert.Contains(files, file => IsIn(file, Path.Combine(Application, "Views")));
        Assert.Contains(files, file => IsIn(file, Modules));
        Assert.Contains(Path.Combine(Application, "App.xaml"), files);
        AssertNoLook(files, FindLooks);
    }

    [Fact]
    public void INT_011_CodeDoesNotDefineTheLook()
    {
        var files = GetFiles(Path.GetDirectoryName(Application)!, "*.cs").Concat(GetFiles(Modules, "*.cs")).ToList();
        Assert.Contains(files, file => IsIn(file, Modules));

        var looks = new CodeLooks(files, LookProperties);
        AssertNoLook(files, file => looks.Find(file, IsTheme(file)));
    }

    [Fact]
    public void INT_014_StylesAreTheOnesOfTheCatalog()
    {
        var found = GetFiles(StyleFolder).SelectMany(FindStyles).Order(StringComparer.Ordinal).ToList();
        var added = found.Except(StyleCatalog.Styles).ToList();
        var missing = StyleCatalog.Styles.Except(found).ToList();
        var repeated = found.Concat(StyleCatalog.Styles).GroupBy(style => style).Where(group => group.Count() > 2).Select(group => group.Key).ToList();

        Assert.True(added.Count + missing.Count + repeated.Count == 0, string.Join(Environment.NewLine,
            added.Select(style => $"Not in the catalog: {style}")
                .Concat(missing.Select(style => $"Missing: {style}"))
                .Concat(repeated.Select(style => $"Repeated: {style}"))
                .Prepend(Refusal)));
    }

    private static void AssertNoLook(IList<string> files, Func<string, IEnumerable<(int Line, string Text)>> find)
    {
        var violations = files.Select(file => (Name: Path.GetRelativePath(Root, file), Found: find(file).ToList()))
            .Where(file => file.Found.Count > 0)
            .OrderBy(file => file.Name, StringComparer.Ordinal)
            .ToList();

        Assert.True(violations.Count == 0,
            $"{violations.Sum(file => file.Found.Count)} looks are defined outside Theming/Styles. {Refusal}{Environment.NewLine}"
            + string.Join(Environment.NewLine, violations.Select(file => $"{file.Name}: {file.Found.Count}"
                + string.Concat(file.Found.Select(found => $"{Environment.NewLine}    line {found.Line}: {found.Text}")))));
    }

    // Every style, also one inside another style. Another shared resource with a look, for example a template, is not a style of the catalog.
    private static IEnumerable<string> FindStyles(string file)
    {
        var root = XDocument.Load(file).Root!;
        foreach (var style in root.Descendants().Where(element => element.Name.LocalName == "Style"))
        {
            var text = $"{GetKey(style) ?? "(no key)"} | {GetName(style.Attribute("TargetType"))} | {GetName(style.Attribute("BasedOn"))}";
            var parent = style.Ancestors().FirstOrDefault(element => element.Name.LocalName == "Style");
            yield return parent is null ? text : $"{text} | inside {GetKey(parent)}";
        }

        if (Path.GetFileName(file) == "Measures.xaml")
            yield break;

        foreach (var element in root.Elements().Where(element => element.Name.LocalName is not ("Style" or "ResourceDictionary.MergedDictionaries")))
            yield return $"{GetKey(element)} | {element.Name.LocalName} | not a style";
    }

    private static string? GetKey(XElement element) => element.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value;

    // {x:Type primitives:Thumb} and primitives:Thumb are the same type, and a base style is a key.
    private static string GetName(XAttribute? attribute) =>
        attribute is null ? "-" : Regex.Replace(attribute.Value, @"\{(x:Type|StaticResource)\s+|\}", "").Split(':')[^1];

    private static bool IsTheme(string file) => IsIn(file, Path.Combine(Application, "Theming")) || IsIn(file, Path.Combine(Path.GetDirectoryName(Application)!, "DesignSystem"));

    private static bool IsIn(string file, string folder) => file.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void INT_012_EveryUsedResourceExists()
    {
        var styles = GetFiles(Path.Combine(Application, "Theming"));
        var shared = styles.SelectMany(GetKeys).Concat(GetColors()).ToHashSet(StringComparer.Ordinal);
        var root = Path.GetFullPath(Path.Combine(Application, "..", "..", ".."));
        var missing = styles.Concat(GetFiles(Path.Combine(Application, "Views"))).Concat(GetFiles(Path.Combine(root, "modules")))
            .SelectMany(file => GetUsedKeys(file).Except(shared).Except(GetKeys(file)).Select(key => $"{Path.GetRelativePath(root, file)}: {key}"))
            .ToList();

        Assert.True(missing.Count == 0, $"These resources do not exist:{Environment.NewLine}{string.Join(Environment.NewLine, missing)}");
    }

    private static IEnumerable<(int Line, string Text)> FindLooks(string file)
    {
        foreach (var element in XDocument.Load(file, LoadOptions.SetLineInfo).Descendants())
        {
            // A property can also be written as an element, for example Button.Background.
            var name = element.Name.LocalName;
            if (LookElements.Contains(name) || (name.Contains('.') && LookProperties.Contains(GetProperty(name))))
                yield return (((IXmlLineInfo)element).LineNumber, $"<{name}>");

            foreach (var attribute in element.Attributes().Where(IsLook))
                yield return (((IXmlLineInfo)attribute).LineNumber, $"{attribute.Name.LocalName}=\"{attribute.Value}\"");
        }
    }

    private static bool IsLook(XAttribute attribute)
    {
        var property = GetProperty(attribute.Name.LocalName);
        return !attribute.IsNamespaceDeclaration
            && (LookProperties.Contains(property)
                || Regex.IsMatch(attribute.Value, "^#([0-9A-Fa-f]{3,4}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")
                || (Regex.IsMatch(property, "(Fill|Stroke|Brush)$") && !attribute.Value.StartsWith('{')));
    }

    private static string GetProperty(string name) => name[(name.LastIndexOf('.') + 1)..];

    private static IEnumerable<string> GetKeys(string file) =>
        XDocument.Load(file).Descendants().Attributes(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml")).Select(attribute => attribute.Value);

    // The colors are in the design system, and each theme has the same ones.
    private static IEnumerable<string> GetColors()
    {
        var assembly = Model.Interface.Single(project => Path.GetFileName(project.FilePath) == "DesignSystem.csproj").Assembly;
        dynamic themes = assembly.GetType("DesignSystem.Themes.ThemeCatalog", true)!.GetProperty("Themes")!.GetValue(null)!;
        var colors = new List<IList<string>>();
        foreach (var theme in themes)
            colors.Add(((IDictionary<string, string>)theme.Colors).Keys.Concat(((IDictionary<string, string>)theme.ColorAliases).Keys).Select(name => $"App.{name}").Order(StringComparer.Ordinal).ToList());

        Assert.All(colors, names => Assert.Equal(colors[0], names));
        return colors[0];
    }

    private static IEnumerable<string> GetUsedKeys(string file) =>
        Regex.Matches(File.ReadAllText(file), @"\{(?:Static|Dynamic)Resource ([A-Za-z][\w.]*)\}").Select(match => match.Groups[1].Value).Distinct();

    private static IList<string> GetFiles(string folder, string pattern = "*.xaml") =>
        Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories)
            .Where(file => !Path.GetRelativePath(folder, file).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .ToList();
}
