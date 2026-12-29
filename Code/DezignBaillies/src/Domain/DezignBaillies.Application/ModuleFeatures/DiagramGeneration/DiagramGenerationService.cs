using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.DiagramGeneration;

namespace DezignBaillies.Application.ModuleFeatures.DiagramGeneration;

public class DiagramGenerationService : IDiagramGenerationService
{
    private IFeatureCatalog _catalog;
    private ISettingsService _settings;

    public DiagramGenerationService(IFeatureCatalog catalog, ISettingsService settings)
    {
        _catalog = catalog;
        _settings = settings;
    }

    public async Task<string> GenerateDiagramAsync(string contributionId, IDiagramContent content, IDiagramOptions options)
    {
        if (!_catalog.DiagramGenerators.TryGetValue(contributionId, out var entry))
            throw new InvalidOperationException($"Diagram generator '{contributionId}' is unavailable.");

        // The catalog only accepts generators with a format. Only the generator understands the settings.
        var settings = await _settings.GetJsonSectionSettings(entry.ContributionInfo.Format!) ?? "{}";
        return await entry.Instance.GenerateDiagramAsync(content.Structure, content.TableIds, content.ColumnIds, options, settings);
    }
}
