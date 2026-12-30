using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Application.Display;

// The persistence may work synchronously, so everything runs in the background.
public class DisplayModelService : IDisplayModelService
{
    private IDisplayModelRepository _repository;
    private IEntityFactory _factory;

    public DisplayModelService(IDisplayModelRepository repository, IEntityFactory factory)
    {
        _repository = repository;
        _factory = factory;
    }

    public async Task<IList<IDisplayModel>> GetAvailableAsync(string contributionId, IDatabase? database)
    {
        return (await GetAllAsync())
            .Where(model => IsOwner(model, database) || IsUser(model, database) || IsUsedByType(model, contributionId))
            .OrderByDescending(model => IsOwner(model, database))
            .ThenBy(model => model.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<IDictionary<int, IDisplayModel>> GetBorrowedAsync()
    {
        return (await GetAllAsync())
            .SelectMany(model => model.Databases.Where(database => !IsOwner(model, database)), (model, database) => (Id: database.Id!.Value, Model: model))
            .ToDictionary(item => item.Id, item => item.Model);
    }

    public async Task<IList<string>> GetSharedNamesAsync(IDatabase database)
    {
        return (await GetAllAsync())
            .Where(model => IsUser(model, database))
            .SelectMany(model => model.Databases)
            .Where(item => item.Id != database.Id)
            .Select(item => item.Name)
            .Order(StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public bool IsLostWithout(IDisplayModel model, IDatabase database) =>
        model.Owner is null && model.Databases.All(item => item.Id == database.Id);

    public Task UseAsync(IDatabase database, IDisplayModel model) => Task.Run(() => _repository.UseAsync(database, model));

    public Task<IDisplaySettings?> GetSettingsAsync(IDatabase database) => Task.Run(() => _repository.GetSettingsAsync(database));

    public Task SaveSettingsAsync(IDatabase database, IDiagramOptions options, ColumnDisplayEnum columnDisplay)
    {
        var settings = _factory.CreateDisplaySettings(options.Layout, options.ShowTypes, options.Marks, columnDisplay);
        return Task.Run(() => _repository.SaveSettingsAsync(database, settings));
    }

    private Task<IList<IDisplayModel>> GetAllAsync() => Task.Run(_repository.GetAllAsync);

    private static bool IsOwner(IDisplayModel model, IDatabase? database) => database is not null && model.Owner?.Id == database.Id;

    private static bool IsUser(IDisplayModel model, IDatabase? database) => database is not null && model.Databases.Any(item => item.Id == database.Id);

    // Two types of databases do not name their schemas in the same way, so nothing would be found again.
    private static bool IsUsedByType(IDisplayModel model, string contributionId) =>
        model.Databases.Any(item => item.ConnectionSettings?.ContributionId == contributionId);
}
