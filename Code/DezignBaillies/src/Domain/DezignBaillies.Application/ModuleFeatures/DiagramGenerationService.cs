using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.ModuleFeatures;

namespace DezignBaillies.Application.ModuleFeatures;

public class DiagramGenerationService : IDiagramGenerationService
{
    private IContributionCatalog _catalog;
    private ISettingsRepository _settings;

    public DiagramGenerationService(IContributionCatalog catalog, ISettingsRepository settings)
    {
        _catalog = catalog;
        _settings = settings;
    }

    public async Task<string> GenerateDiagramAsync(string contributionId, IDiagramContent content, IDiagramOptions options)
    {
        if (!_catalog.DiagramGenerators.TryGetValue(contributionId, out var entry))
            throw new InvalidOperationException($"Diagram generator '{contributionId}' is unavailable.");

        // The catalog only accepts generators with a format. Only the generator understands the settings.
        var settings = await _settings.GetJsonSectionSettings(entry.Contribution.DiagramFormat!) ?? "{}";
        return await entry.Instance.GenerateDiagramAsync(content.Structure, content.TableIds, content.ColumnIds, options, settings);
    }
}
