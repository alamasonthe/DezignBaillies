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

    [Fact]
    public void INT_011_Views_DoNotDefineTheLook()
    {
        var files = GetFiles(Path.Combine(Application, "Views"));
        Assert.NotEmpty(files);
        var violations = files.Select(file => (Name: Path.GetRelativePath(Application, file), Found: FindLooks(file).ToList()))
            .Where(file => file.Found.Count > 0)
            .OrderBy(file => file.Name, StringComparer.Ordinal)
            .ToList();

        Assert.True(violations.Count == 0,
            $"{violations.Sum(file => file.Found.Count)} looks are defined in the views. Define each one in a style of Theming/Styles, and use its key in the view.{Environment.NewLine}"
            + string.Join(Environment.NewLine, violations.Select(file => $"{file.Name}: {file.Found.Count}"
                + string.Concat(file.Found.Select(found => $"{Environment.NewLine}    line {found.Line}: {found.Text}")))));
    }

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

    private static IList<string> GetFiles(string folder) =>
        Directory.EnumerateFiles(folder, "*.xaml", SearchOption.AllDirectories)
            .Where(file => !Path.GetRelativePath(folder, file).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .ToList();
}
