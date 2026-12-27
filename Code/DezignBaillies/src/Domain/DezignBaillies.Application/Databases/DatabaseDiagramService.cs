using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Application.Databases;

public class DatabaseDiagramService : IDatabaseDiagramService
{
    private IDatabaseRepository _repository;
    private IFeatureCatalog _catalog;
    private IDiagramGenerationService _generation;
    private IDiagramStorage _storage;

    public DatabaseDiagramService(IDatabaseRepository repository, IFeatureCatalog catalog,
        IDiagramGenerationService generation, IDiagramStorage storage)
    {
        _repository = repository;
        _catalog = catalog;
        _generation = generation;
        _storage = storage;
    }

    public Task<string> GenerateAsync(IDatabase database)
    {
        // Modules and persistence may work synchronously, so everything runs in the background.
        return Task.Run(() => GenerateAndSaveAsync(database));
    }

    private async Task<string> GenerateAndSaveAsync(IDatabase database)
    {
        // The user cannot choose a generator yet, so the first one by label is used.
        var generator = _catalog.DiagramGenerators.Values
            .Select(entry => entry.ContributionInfo)
            .OrderBy(info => info.Label, StringComparer.Ordinal)
            .FirstOrDefault()
            ?? throw new InvalidOperationException("No diagram generator is available.");
        var structure = database.Id is { } id ? await _repository.GetStructureAsync(id) : null;
        if (structure is null)
            throw new InvalidOperationException("The database has not been analyzed.");

        var diagram = await _generation.GenerateDiagramAsync(generator.Id, structure);
        return await _storage.SaveAsync(database.Name, generator.Format!, diagram);
    }
}
