using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.ModuleFeatures;

namespace DezignBaillies.Application.Diagrams;

public class DatabaseDiagramService : IDatabaseDiagramService
{
    private static string LayoutKey { get; set; } = "DiagramLayout";
    private static string ShowTypesKey { get; set; } = "ShowTypes";
    private static IDictionary<ColumnMarkEnum, string> MarkKeys { get; set; } = new Dictionary<ColumnMarkEnum, string>
    {
        [ColumnMarkEnum.Favorite] = "ShowFavorites",
        [ColumnMarkEnum.PerspectiveFavorite] = "ShowPerspectiveFavorites"
    };

    private IFeatureCatalog _catalog;
    private IDiagramGenerationService _generation;
    private IDiagramVisualizationService _visualization;
    private ISettingsRepository _settings;

    public DatabaseDiagramService(IFeatureCatalog catalog, IDiagramGenerationService generation,
        IDiagramVisualizationService visualization, ISettingsRepository settings)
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
        foreach (var (mark, key) in MarkKeys)
        {
            if (bool.TryParse(await _settings.GetSetting(key), out var isShown) && !isShown)
                options.Marks.Remove(mark);
        }

        return options;
    }

    public IDiagramOptions CreateOptions(DiagramLayoutEnum layout, bool showTypes, IList<ColumnMarkEnum> marks) =>
        new DiagramOptions { Layout = layout, ShowTypes = showTypes, Marks = marks };

    public async Task<IDatabaseDiagram> GenerateAsync(IDiagramContent content, IDiagramOptions options)
    {
        var engine = await _settings.GetSetting("DiagramEngine");
        var formats = _catalog.DiagramViewers.Values.Select(entry => entry.ContributionInfo.Format).ToHashSet(StringComparer.Ordinal);
        var generators = _catalog.DiagramGenerators.Values;
        var compatible = generators.Where(entry => formats.Contains(entry.ContributionInfo.Format));
        var generator = GetFirst(compatible.Where(entry => entry.ContributionInfo.Format == engine))
            ?? GetFirst(compatible)
            ?? GetFirst(generators)
            ?? throw new InvalidOperationException("No diagram generator is available.");

        // A diagram that cannot be shown is not generated.
        FindViewer(generator.Format!);

        // Without column to mark, no space is lost.
        var marks = options.Marks.Where(content.ColumnMarks.ContainsKey).ToList();
        if (marks.Count < options.Marks.Count)
            options = CreateOptions(options.Layout, options.ShowTypes, marks);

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
