using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Extensions;
using ArchUnitNET.Loader;
using DezignBaillies.ArchitectureTests.Common;
using Xunit;

namespace Architecture;

/// <summary>
/// The folders of the WPF application. Each rule names its known exceptions, and fails when one of them is no longer needed.
/// </summary>
[Trait("Nature", "Architecture")]
public class InterfaceLayerTests
{
    private static string[] Layers { get; set; } = ["Dtos", "Adapters", "Services", "ViewModels", "Views", "Theming"];

    private static System.Reflection.Assembly Application { get; set; } =
        new ArchitectureModel().Interface.Single(project => Path.GetFileName(project.FilePath) == "DezignBaillies.csproj").Assembly;

    private static IList<IType> Types { get; set; } = new ArchLoader().LoadAssembly(Application).Build().Types.ToList();

    [Fact]
    public void INT_003_Dtos_ContainOnlyData()
    {
        AssertUsers("Dtos", target => IsIn(target, "Adapters", "Services", "ViewModels", "Views", "Theming"));

        // An enumeration of the domain is a value. An interface of the domain is not.
        AssertUsers("Dtos", target => target is Interface && IsContract(target));
    }

    [Fact]
    public void INT_004_Adapters_ConvertWithoutState()
    {
        AssertUsers("Adapters", target => IsIn(target, "Services", "Views", "Theming"));
        AssertUsers("Adapters", IsWpf);

        // Only what the constructor receives is kept.
        var fields = GetClasses("Adapters")
            .SelectMany(type => type.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static
                | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
            .Where(field => !field.Name.EndsWith(">P", StringComparison.Ordinal));
        Assert.Empty(fields);
    }

    [Fact]
    public void INT_005_Services_DoNotKnowTheScreens()
    {
        AssertUsers("Services", target => IsIn(target, "Views", "ViewModels"));
    }

    [Fact]
    public void INT_006_ViewModels_DoNotKnowTheViews()
    {
        AssertUsers("ViewModels", target => IsIn(target, "Views", "Theming"));

        // The width of a column is a value, not a control.
        AssertUsers("ViewModels", target => IsWpf(target) && target.FullName != "System.Windows.GridLength");
    }

    [Fact]
    public void INT_007_Views_DoNotCallTheDomain() =>
        AssertUsers("Views", target => IsContract(target) && (target.Name.EndsWith("Service", StringComparison.Ordinal) || target.Name.EndsWith("Storage", StringComparison.Ordinal) || target.Name.EndsWith("Repository", StringComparison.Ordinal)));

    [Fact]
    public void INT_008_Theming_DoesNotKnowTheApplication() =>
        AssertUsers("Theming", target => IsIn(target, "Dtos", "Adapters", "Services", "ViewModels", "Views"));

    [Fact]
    public void INT_009_NamesMatchFolders()
    {
        AssertNames("Dtos", "Dto", []);
        AssertNames("Adapters", "Adapter", []);

        // Two interfaces describe the dialogs that the views show.
        AssertNames("Services", "Service", ["IFileDialog", "IMessageDialog"], "ThemeService");

        // One class creates the view models, and one interface describes the dialog that shows one of them.
        AssertNames("ViewModels", "ViewModel", ["IConnectionDialog", "ViewModelFactory"]);
    }

    [Fact]
    public void INT_010_EveryClassHasAFolder()
    {
        var classes = Application.GetTypes()
            .Where(type => !type.IsNested && type.Namespace?.StartsWith("DezignBaillies", StringComparison.Ordinal) == true && !Layers.Any(layer => IsInFolder(type, layer)))
            .Select(type => type.Name);
        Assert.Equal(["App"], classes);
    }

    // The name of a generic class ends with the number of its types, which is not in the code.
    private static void AssertNames(string layer, string suffix, IList<string> otherNames, params string[] exceptions)
    {
        Assert.Equal(otherNames, GetClasses(layer).Select(type => type.Name.Split('`')[0]).Where(name => !name.EndsWith(suffix, StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        var others = Application.GetTypes()
            .Where(type => !type.IsNested && !IsInFolder(type, layer) && type.Name.EndsWith(suffix, StringComparison.Ordinal))
            .Select(type => type.Name).Order(StringComparer.Ordinal);
        Assert.Equal(exceptions, others);
    }

    // The nested classes made by the compiler count for the class that contains them.
    private static void AssertUsers(string layer, Func<IType, bool> isForbidden, params string[] exceptions)
    {
        var sources = Types.Where(type => IsIn(type, layer)).ToList();
        Assert.NotEmpty(sources);
        var users = sources
            .Where(type => type.GetTypeDependencies().Any(isForbidden))
            .Select(type => type.FullName.Split('+', '/')[0].Split('.')[^1])
            .Distinct().Order(StringComparer.Ordinal);
        Assert.Equal(exceptions, users);
    }

    private static IList<System.Type> GetClasses(string layer)
    {
        var classes = Application.GetTypes().Where(type => !type.IsNested && IsInFolder(type, layer)).ToList();
        Assert.NotEmpty(classes);
        return classes;
    }

    private static bool IsInFolder(System.Type type, string layer) => $"{type.Namespace}.".StartsWith($"DezignBaillies.{layer}.", StringComparison.Ordinal);

    private static bool IsIn(IType type, params string[] layers) =>
        layers.Any(layer => type.FullName.StartsWith($"DezignBaillies.{layer}.", StringComparison.Ordinal));

    private static bool IsContract(IType type) => type.FullName.StartsWith("DezignBaillies.Contracts.", StringComparison.Ordinal);

    private static bool IsWpf(IType type) => type.FullName.StartsWith("System.Windows.", StringComparison.Ordinal);
}
