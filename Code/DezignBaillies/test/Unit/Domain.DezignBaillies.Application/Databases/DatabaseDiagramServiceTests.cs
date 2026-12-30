using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Databases;
using DezignBaillies.Application.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Application.ModuleFeatures.DiagramVisualization;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DatabaseDiagramServiceTests
{
    private FeatureCatalog Catalog { get; set; } = new();
    private IDiagramOptions Options { get; set; } = new DiagramOptions { Marks = [] };
    private IDatabaseStructure Structure { get; set; } = new DatabaseStructure();

    [Fact]
    public async Task FirstGeneratorAndFirstViewerOfItsFormatAreUsed()
    {
        var otherGenerator = Add(Catalog.DiagramGenerators, new TestDiagramGeneration(), "Second", "text");
        var generator = Add(Catalog.DiagramGenerators, new TestDiagramGeneration(), "First", "drawio");
        var wrongFormat = Add(Catalog.DiagramViewers, new TestDiagramVisualization(), "A viewer", "text");
        var otherViewer = Add(Catalog.DiagramViewers, new TestDiagramVisualization(), "C viewer", "drawio");
        var viewer = Add(Catalog.DiagramViewers, new TestDiagramVisualization(), "B viewer", "drawio");

        // The extension of a format can differ from its name.
        Catalog.DiagramGenerators["First"].ContributionInfo.FileExtension = "xml";
        var diagram = await OpenAsync();

        Assert.Same(viewer.View, diagram.Viewer);
        Assert.Equal(("diagram", "drawio", "xml"), (diagram.Text, diagram.Format, diagram.FileExtension));

        Assert.Same(Structure, generator.ReceivedStructure);
        Assert.Same(Options, generator.ReceivedOptions);
        Assert.Equal("diagram", viewer.ReceivedDiagram);
        Assert.Null(otherGenerator.ReceivedStructure);
        Assert.Null(wrongFormat.ReceivedDiagram);
        Assert.Null(otherViewer.ReceivedDiagram);
    }

    [Fact]
    public async Task MissingGeneratorOrViewerIsExplained()
    {
        await CheckErrorAsync("No diagram generator is available.");

        var generator = Add(Catalog.DiagramGenerators, new TestDiagramGeneration(), "Generator", "drawio");
        Add(Catalog.DiagramViewers, new TestDiagramVisualization(), "Text viewer", "text");
        await CheckErrorAsync("No viewer is available for the format 'drawio'.");
        Assert.Null(generator.ReceivedStructure);
    }

    [Theory]
    [InlineData(null, null, DiagramLayoutEnum.Horizontal, true)]
    [InlineData("Vertical", "false", DiagramLayoutEnum.Vertical, false)]
    [InlineData("Horizontal", "True", DiagramLayoutEnum.Horizontal, true)]
    [InlineData("7", "maybe", DiagramLayoutEnum.Horizontal, true)]
    public async Task DefaultOptionsComeFromTheSettings(string? layout, string? showTypes, DiagramLayoutEnum expectedLayout, bool expectedTypes)
    {
        var settings = new TestSettingsStorage();
        if (layout is not null)
            settings.Values["DiagramLayout"] = layout;
        if (showTypes is not null)
            settings.Values["ShowTypes"] = showTypes;

        var options = await CreateService(settings).GetDefaultOptionsAsync();
        Assert.Equal((expectedLayout, expectedTypes), (options.Layout, options.ShowTypes));
    }

    [Theory]
    [InlineData(null, null, "Favorite PerspectiveFavorite")]
    [InlineData("false", "maybe", "PerspectiveFavorite")]
    [InlineData("true", "false", "Favorite")]
    [InlineData("false", "false", "")]
    public async Task DefaultMarksComeFromTheSettings(string? favorites, string? perspectiveFavorites, string expected)
    {
        var settings = new TestSettingsStorage();
        if (favorites is not null)
            settings.Values["ShowFavorites"] = favorites;
        if (perspectiveFavorites is not null)
            settings.Values["ShowPerspectiveFavorites"] = perspectiveFavorites;
        Assert.Equal(expected, string.Join(' ', (await CreateService(settings).GetDefaultOptionsAsync()).Marks));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public async Task SpaceForTheMarksIsAskedOnlyWhenAColumnCanBeMarked(int markCount, int expected)
    {
        var generator = Add(Catalog.DiagramGenerators, new TestDiagramGeneration(), "Generator", "drawio");
        Add(Catalog.DiagramViewers, new TestDiagramVisualization(), "Viewer", "drawio");
        var service = CreateService(new TestSettingsStorage());
        var content = new DiagramContent { Structure = Structure };
        foreach (var mark in Enum.GetValues<ColumnMarkEnum>().Take(markCount))
            content.ColumnMarks.Add(mark, new Dictionary<string, bool> { ["column"] = false });
        await service.GenerateAsync(content, service.CreateOptions(DiagramLayoutEnum.Vertical, false, Enum.GetValues<ColumnMarkEnum>()));
        var options = generator.ReceivedOptions!;
        Assert.Equal((DiagramLayoutEnum.Vertical, false, expected), (options.Layout, options.ShowTypes, options.Marks.Count));
    }

    private async Task CheckErrorAsync(string message)
    {
        Assert.Equal(message, (await Assert.ThrowsAsync<InvalidOperationException>(OpenAsync)).Message);
    }

    private static T Add<T, TContract>(IDictionary<string, ICatalogEntry<TContract>> entries, T instance, string label, string format)
        where T : TContract
    {
        entries.Add(label, new CatalogEntry<TContract>
        {
            ModuleInfo = new TestModuleInfo(),
            ContributionInfo = new TestContributionInfo { Id = label, Label = label, Format = format },
            Instance = instance
        });
        return instance;
    }

    private async Task<IDatabaseDiagram> OpenAsync()
    {
        var service = CreateService(new TestSettingsStorage());
        var diagram = await service.GenerateAsync(new DiagramContent { Structure = Structure }, Options);
        Assert.Null(diagram.Viewer);
        diagram.Viewer = await service.CreateViewerAsync(diagram);
        return diagram;
    }

    private DatabaseDiagramService CreateService(TestSettingsStorage settings) =>
        new(Catalog, new DiagramGenerationService(Catalog, settings), new DiagramVisualizationService(Catalog), settings);
}
