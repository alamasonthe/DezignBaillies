using DezignBaillies.Application;
using DezignBaillies.Application.Display;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Persistence;

namespace TestSupport;

/// <summary>The storage of the display settings, in memory.</summary>
public class DisplayModelRepositoryStub : IDisplayModelRepository
{
    public IList<IDisplayModel> Models { get; set; } = [];
    public Dictionary<int, IDisplaySettings> Settings { get; set; } = [];
    public string? Error { get; set; }

    public IDisplayModelService CreateService() => new ImmediateService(this);

    public IDatabase Add(int id, string name)
    {
        var factory = new EntityFactory();
        var database = factory.CreateDatabase(id, name, null, factory.CreateConnectionSettings("test", null), null);
        Models.Add(factory.CreateDisplayModel(id, name, database, [database]));
        return database;
    }

    public IDisplayModel Find(IDatabase database) => Models.Single(model => model.Databases.Any(user => user.Id == database.Id));

    public Task<IList<IDisplayModel>> GetAllAsync() => Task.FromResult(Models);

    public Task UseAsync(IDatabase database, IDisplayModel model)
    {
        if (Error is not null)
            throw new InvalidOperationException(Error);

        var current = Find(database);
        current.Databases = current.Databases.Where(user => user.Id != database.Id).ToList();
        model.Databases = [.. model.Databases, database];
        return Task.CompletedTask;
    }

    public Task<IDisplaySettings?> GetSettingsAsync(IDatabase database) => Task.FromResult(
        Models.Count > 0 && Settings.TryGetValue(Find(database).Id, out var settings) ? settings : null);

    public Task SaveSettingsAsync(IDatabase database, IDisplaySettings settings)
    {
        if (Models.Count > 0)
            Settings[Find(database).Id] = settings;
        return Task.CompletedTask;
    }

    /// <summary>The same rules, without another thread for the settings. The pages are then ready at once.</summary>
    private class ImmediateService(DisplayModelRepositoryStub repository) : DisplayModelService(repository, new EntityFactory()), IDisplayModelService
    {
        Task<IDisplaySettings?> IDisplayModelService.GetSettingsAsync(IDatabase database) => repository.GetSettingsAsync(database);

        Task IDisplayModelService.SaveSettingsAsync(IDatabase database, IDiagramOptions options, ColumnDisplayEnum columnDisplay) =>
            repository.SaveSettingsAsync(database, new EntityFactory().CreateDisplaySettings(options.Layout, options.ShowTypes, options.Marks, columnDisplay));
    }
}
