using DezignBaillies.Adapters;
using DezignBaillies.Application;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Modules;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ConnectionsAdapterTests
{
    private FeatureCatalog Catalog { get; set; } = new();

    [Fact]
    public void OnlyDatabaseAnalysesWithAWpfPageAreListedByLabel()
    {
        AddAnalysis("second", "SQLite", InterfaceTypeEnum.Wpf);
        AddAnalysis("first", "Oracle", InterfaceTypeEnum.Wpf);
        AddAnalysis("hidden", "Without WPF");
        Catalog.DiagramGenerators.Add("generator", new CatalogEntry<IDiagramGeneration>
        {
            ModuleInfo = new Metadata(),
            ContributionInfo = new Metadata { Label = "Generator", SupportedInterfaceTypes = [InterfaceTypeEnum.Wpf] },
            Instance = null!
        });

        var items = CreateAdapter().GetDatabaseAnalyses();

        Assert.Equal(["Oracle", "SQLite"], items.Select(item => item.Label));
        Assert.Equal(["first", "second"], items.Select(item => item.ContributionId));
        Assert.All(items, item => Assert.Equal("Example module", item.ModuleName));
    }

    [Fact]
    public void EmptyCatalogGivesAnEmptyList()
    {
        Assert.Empty(CreateAdapter().GetDatabaseAnalyses());
    }

    [Fact]
    public void ConnectReturnsTheSettingsEnteredInThePageOfTheSelectedAnalysis()
    {
        AddAnalysis("other", "Other", InterfaceTypeEnum.Wpf);
        var selected = AddAnalysis("selected", "Selected", InterfaceTypeEnum.Wpf);
        var settings = CreateKnownSettings();

        var result = CreateAdapter().Connect(settings, page =>
        {
            Assert.Same(selected.Page, page);
            Assert.Equal("known", selected.ReceivedSettings);
            return true;
        });

        Assert.Same(settings, result);
        Assert.Equal("entered", settings.ConnectionSettingsJson);
        CheckIdentity(settings);
    }

    [Fact]
    public void CancelReturnsNothingAndLeavesTheSettingsUnchanged()
    {
        AddAnalysis("selected", "Selected", InterfaceTypeEnum.Wpf);
        var settings = CreateKnownSettings();

        Assert.Null(CreateAdapter().Connect(settings, _ => false));

        Assert.Equal("known", settings.ConnectionSettingsJson);
        CheckIdentity(settings);
    }

    [Fact]
    public void ConnectRequiresAPage()
    {
        AddAnalysis("selected", "Selected", InterfaceTypeEnum.Wpf).Page = null;

        Assert.Throws<InvalidOperationException>(() => CreateAdapter().Connect(CreateKnownSettings(), _ => true));
    }

    [Fact]
    public void NewConnectionHasNoIdAndNoName()
    {
        AddAnalysis("selected", "Selected", InterfaceTypeEnum.Wpf);

        var settings = CreateAdapter().CreateConnectionSettings("selected");

        Assert.Null(settings.Id);
        Assert.Empty(settings.Name);
        Assert.Equal("selected", settings.ContributionId);
    }

    private static IConnectionSettings CreateKnownSettings() =>
        new EntityFactory().CreateConnectionSettings(42, "My database", "selected", "known");

    private static void CheckIdentity(IConnectionSettings settings)
    {
        Assert.Equal(42, settings.Id);
        Assert.Equal("My database", settings.Name);
        Assert.Equal("selected", settings.ContributionId);
    }

    private ConnectionsAdapter CreateAdapter() => new(Catalog, new DatabaseAnalysisService(Catalog));

    private AnalysisStub AddAnalysis(string id, string label, params InterfaceTypeEnum[] interfaceTypes)
    {
        var analysis = new AnalysisStub();
        Catalog.DatabaseAnalyses.Add(id, new CatalogEntry<IDatabaseAnalysis>
        {
            ModuleInfo = new Metadata(),
            ContributionInfo = new Metadata { Id = id, Label = label, SupportedInterfaceTypes = interfaceTypes.ToList() },
            Instance = analysis
        });
        return analysis;
    }

    private class PageStub : IConnectionPage
    {
        public string GetConnectionSettingsJson() => "entered";
    }

    private class AnalysisStub : IDatabaseAnalysis
    {
        public string? ReceivedSettings { get; set; }
        public IConnectionPage? Page { get; set; } = new PageStub();

        public string CreateConnectionSettings() => "{}";
        public IConnectionPage? GetConnectionPage(InterfaceTypeEnum interfaceType, string connectionSettingsJson)
        {
            ReceivedSettings = connectionSettingsJson;
            return Page;
        }

        public object? GetSettingsPage(InterfaceTypeEnum interfaceType, string settingsJson) => null;

        public Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(string connectionSettingsJson) =>
            throw new NotSupportedException();

        public Task<IDatabaseStructure> ExtractStructureAsync(string connectionSettingsJson) =>
            throw new NotSupportedException();
    }

    private class Metadata : IModuleInfo, IContributionInfo
    {
        public string Name { get; set; } = "Example module";
        public string Version { get; set; } = "1.0.0";
        public string Author { get; set; } = "";
        public string Description { get; set; } = "";
        public string FilePath { get; set; } = "module.json";
        public string Id { get; set; } = "";
        public ContributionTypeEnum? Type { get; set; }
        public string Label { get; set; } = "";
        public IList<InterfaceTypeEnum> SupportedInterfaceTypes { get; set; } = [];
    }
}
