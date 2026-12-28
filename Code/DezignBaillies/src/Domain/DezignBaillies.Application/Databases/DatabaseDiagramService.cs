using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Contracts.ModuleFeatures.DiagramVisualization;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Application.Databases;

public class DatabaseDiagramService : IDatabaseDiagramService
{
    private IDatabaseRepository _repository;
    private IFeatureCatalog _catalog;
    private IDiagramGenerationService _generation;
    private IDiagramVisualizationService _visualization;

    public DatabaseDiagramService(IDatabaseRepository repository, IFeatureCatalog catalog,
        IDiagramGenerationService generation, IDiagramVisualizationService visualization)
    {
        _repository = repository;
        _catalog = catalog;
        _generation = generation;
        _visualization = visualization;
    }

    public async Task<IDatabaseDiagram> OpenAsync(IDatabase database)
    {
        // The user cannot choose yet, so the first generator and the first viewer of its format are used.
        var generator = GetFirst(_catalog.DiagramGenerators.Values)
            ?? throw new InvalidOperationException("No diagram generator is available.");
        var viewer = GetFirst(_catalog.DiagramViewers.Values.Where(entry => entry.ContributionInfo.Format == generator.Format))
            ?? throw new InvalidOperationException($"No viewer is available for the format '{generator.Format}'.");

        // Modules and persistence may work synchronously, so the generation runs in the background.
        var text = await Task.Run(() => GenerateAsync(database, generator.Id));
        return new DatabaseDiagram
        {
            Text = text,
            // The catalog only accepts generators with a format and a file extension.
            Format = generator.Format!,
            FileExtension = generator.FileExtension!,
            Viewer = await _visualization.GetViewerAsync(viewer.Id, text)
                ?? throw new InvalidOperationException($"The viewer '{viewer.Label}' returned nothing to show.")
        };
    }

    private async Task<string> GenerateAsync(IDatabase database, string generatorId)
    {
        var structure = database.Id is { } id ? await _repository.GetStructureAsync(id) : null;
        if (structure is null)
            throw new InvalidOperationException("The database has not been analyzed.");

        return await _generation.GenerateDiagramAsync(generatorId, structure);
    }

    private static IContributionInfo? GetFirst<T>(IEnumerable<ICatalogEntry<T>> entries)
    {
        return entries.Select(entry => entry.ContributionInfo)
            .OrderBy(info => info.Label, StringComparer.Ordinal)
            .FirstOrDefault();
    }
}
