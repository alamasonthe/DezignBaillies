using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Contracts.ModuleFeatures.DiagramVisualization;

namespace DezignBaillies.Application.Databases;

public class DatabaseDiagramService : IDatabaseDiagramService
{
    private static string LayoutKey { get; set; } = "DiagramLayout";
    private static string ShowTypesKey { get; set; } = "ShowTypes";
    private static string ShowFavoritesKey { get; set; } = "ShowFavorites";

    private IFeatureCatalog _catalog;
    private IDiagramGenerationService _generation;
    private IDiagramVisualizationService _visualization;
    private ISettingsService _settings;

    public DatabaseDiagramService(IFeatureCatalog catalog, IDiagramGenerationService generation,
        IDiagramVisualizationService visualization, ISettingsService settings)
    {
        _catalog = catalog;
        _generation = generation;
        _visualization = visualization;
        _settings = settings;
    }

    public async Task<IDiagramOptions> GetDefaultOptionsAsync()
    {
        var options = new DiagramOptions();
        if (Enum.TryParse<DiagramLayoutEnum>(await _settings.GetSetting(LayoutKey), out var layout) && Enum.IsDefined(layout))
            options.Layout = layout;
        if (bool.TryParse(await _settings.GetSetting(ShowTypesKey), out var showTypes))
            options.ShowTypes = showTypes;
        if (bool.TryParse(await _settings.GetSetting(ShowFavoritesKey), out var showFavorites))
            options.ShowFavorites = showFavorites;
        return options;
    }

    public IDiagramOptions CreateOptions(DiagramLayoutEnum layout, bool showTypes, bool showFavorites) =>
        new DiagramOptions { Layout = layout, ShowTypes = showTypes, ShowFavorites = showFavorites };

    public async Task<IDatabaseDiagram> GenerateAsync(IDiagramContent content, IDiagramOptions options)
    {
        // The user cannot choose yet, so the first generator is used.
        var generator = GetFirst(_catalog.DiagramGenerators.Values)
            ?? throw new InvalidOperationException("No diagram generator is available.");

        // A diagram that cannot be shown is not generated.
        FindViewer(generator.Format!);

        // Without column to mark, no space is lost.
        if (options.ShowFavorites && content.FavoriteColumns.Count == 0)
            options = CreateOptions(options.Layout, options.ShowTypes, false);

        // Modules may work synchronously, so the generation runs in the background.
        var text = await Task.Run(() => _generation.GenerateDiagramAsync(generator.Id, content, options));
        return new DatabaseDiagram
        {
            Text = text,
            // The catalog only accepts generators with a format and a file extension.
            Format = generator.Format!,
            FileExtension = generator.FileExtension!
        };
    }

    public async Task<object> CreateViewerAsync(IDatabaseDiagram diagram)
    {
        var viewer = FindViewer(diagram.Format);
        return await _visualization.GetViewerAsync(viewer.Id, diagram.Text)
            ?? throw new InvalidOperationException($"The viewer '{viewer.Label}' returned nothing to show.");
    }

    // The first viewer is used, as for the generator.
    private IContributionInfo FindViewer(string format)
    {
        return GetFirst(_catalog.DiagramViewers.Values.Where(entry => entry.ContributionInfo.Format == format))
            ?? throw new InvalidOperationException($"No viewer is available for the format '{format}'.");
    }

    private static IContributionInfo? GetFirst<T>(IEnumerable<ICatalogEntry<T>> entries)
    {
        return entries.Select(entry => entry.ContributionInfo)
            .OrderBy(info => info.Label, StringComparer.Ordinal)
            .FirstOrDefault();
    }
}
