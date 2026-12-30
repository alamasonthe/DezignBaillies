using DezignBaillies.Application.Databases;
using DezignBaillies.Services;
using DezignBaillies.Application;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.ModuleFeatures;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Contracts.Modules;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ConnectionsServiceTests
{
    private FeatureCatalog Catalog { get; set; } = new();
    private DatabaseNaming Naming { get; set; } = new([]);

    [Fact]
    public void OnlyDatabaseAnalysesAreListedByLabel()
    {
        AddAnalysis("second", "SQLite");
        AddAnalysis("first", "Oracle");
        Catalog.DiagramGenerators.Add("generator", new CatalogEntry<IDiagramGeneration>
        {
            ModuleInfo = new Metadata(),
            ContributionInfo = new Metadata { Label = "Generator" },
            Instance = null!
        });

        var items = CreateService().GetDatabaseAnalyses();

        Assert.Equal(["Oracle", "SQLite"], items.Select(item => item.Label));
        Assert.Equal(["first", "second"], items.Select(item => item.ContributionId));
        Assert.All(items, item => Assert.Equal("Example module", item.ModuleName));
    }

    [Fact]
    public void EmptyCatalogGivesAnEmptyList()
    {
        Assert.Empty(CreateService().GetDatabaseAnalyses());
    }

    [Fact]
    public void ConnectReturnsTheNameAndSettingsEnteredInThePageOfTheSelectedAnalysis()
    {
        AddAnalysis("other", "Other");
        var selected = AddAnalysis("selected", "Selected");
        var settings = CreateKnownSettings();

        var result = CreateService().Connect(settings, Naming, page =>
        {
            Assert.Same(selected.Page, page);
            Assert.Equal("known", selected.ReceivedSettings);
            Assert.Same(Naming, selected.ReceivedNaming);
            return true;
        });

        Assert.Equal("Entered name", result);
        Assert.Equal("entered", settings.ConnectionSettingsJson);
        Assert.Equal("selected", settings.ContributionId);
    }

    [Fact]
    public void CancelReturnsNothingAndLeavesTheSettingsUnchanged()
    {
        AddAnalysis("selected", "Selected");
        var settings = CreateKnownSettings();

        Assert.Null(CreateService().Connect(settings, Naming, _ => false));

        Assert.Equal("known", settings.ConnectionSettingsJson);
        Assert.Equal("selected", settings.ContributionId);
    }

    [Fact]
    public void ConnectRequiresAPage()
    {
        AddAnalysis("selected", "Selected").Page = null;

        Assert.Throws<InvalidOperationException>(() => CreateService().Connect(CreateKnownSettings(), Naming, _ => true));
    }

    [Fact]
    public void NewConnectionUsesTheSelectedAnalysis()
    {
        AddAnalysis("selected", "Selected");

        var settings = CreateService().CreateConnectionSettings("selected");

        Assert.Equal("selected", settings.ContributionId);
        Assert.Equal("{}", settings.ConnectionSettingsJson);
    }

    [Fact]
    public void EditionWorksOnACopyOfTheSettings()
    {
        AddAnalysis("selected", "Selected");
        var factory = new EntityFactory();
        var database = factory.CreateDatabase(1, "Sales", null, CreateKnownSettings(), null, factory.CreateDatabaseStructure([]));

        var settings = CreateService().GetConnectionSettings(database);
        Assert.Equal(("selected", "known"), (settings.ContributionId, settings.ConnectionSettingsJson));
        settings.ConnectionSettingsJson = "changed";
        Assert.Equal("known", database.ConnectionSettings!.ConnectionSettingsJson);

        // Another Windows account saved them.
        database.ConnectionSettings.ConnectionSettingsJson = null;
        Assert.Equal("{}", CreateService().GetConnectionSettings(database).ConnectionSettingsJson);
        Assert.Equal(("Selected", "missing"), (CreateService().GetLabel("selected"), CreateService().GetLabel("missing")));
    }

    private static IConnectionSettings CreateKnownSettings() =>
        new EntityFactory().CreateConnectionSettings("selected", "known");

    private ConnectionsService CreateService() => new(Catalog, new DatabaseAnalysisService(Catalog));

    private AnalysisStub AddAnalysis(string id, string label)
    {
        var analysis = new AnalysisStub();
        Catalog.DatabaseAnalyses.Add(id, new CatalogEntry<IDatabaseAnalysis>
        {
            ModuleInfo = new Metadata(),
            ContributionInfo = new Metadata { Id = id, Label = label },
            Instance = analysis
        });
        return analysis;
    }

    private class PageStub : IConnectionPage
    {
        public string GetDatabaseName() => "Entered name";
        public string GetConnectionSettingsJson() => "entered";
    }

    private class AnalysisStub : IDatabaseAnalysis
    {
        public string? ReceivedSettings { get; set; }
        public IDatabaseNaming? ReceivedNaming { get; set; }
        public IConnectionPage? Page { get; set; } = new PageStub();

        public string CreateConnectionSettings() => "{}";
        public IConnectionPage? GetConnectionPage(string connectionSettingsJson, IDatabaseNaming naming)
        {
            ReceivedNaming = naming;
            ReceivedSettings = connectionSettingsJson;
            return Page;
        }

        public object? GetSettingsPage(string settingsJson) => null;

        public Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(string connectionSettingsJson) =>
            throw new NotSupportedException();

        public Task<IDatabaseStructure> ExtractStructureAsync(string connectionSettingsJson) =>
            throw new NotSupportedException();
    }

    internal class Metadata : IModuleInfo, IContributionInfo
    {
        public string Name { get; set; } = "Example module";
        public string Version { get; set; } = "1.0.0";
        public string Author { get; set; } = "";
        public string Description { get; set; } = "";
        public string FilePath { get; set; } = "module.json";
        public string? Format { get; set; }
        public string? FileExtension { get; set; }
        public string? Dialect { get; set; }
        public string Id { get; set; } = "";
        public ContributionTypeEnum? Type { get; set; }
        public string Label { get; set; } = "";
    }
}
