using DezignBaillies.Application.Display;
using DezignBaillies.ViewModels.Databases;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Persistence;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DisplaySettingsViewModelTests
{
    private RepositoryStub Repository { get; set; } = new();

    [Fact]
    public async Task ChoiceIsAppliedOnlyWhenItIsSaved()
    {
        var sales = Repository.Add(1, "Sales");
        Repository.Add(2, "Archives");
        var settings = new DisplaySettingsViewModel(Repository.CreateService());
        await settings.LoadAsync("test", sales);
        Assert.Equal(["Its own", "Same as Archives"], settings.Items.Select(item => item.Name));
        Assert.Equal((true, false, "Its own"), (settings.HasChoice, settings.IsChanged, settings.Selected!.Name));

        settings.Selected = settings.Items[1];
        Assert.True(settings.IsChanged);
        Assert.Equal(1, Repository.Find(sales).Id);
        Assert.Null(await settings.SaveAsync(sales));
        Assert.Equal(2, Repository.Find(sales).Id);

        Repository.Error = "The database is locked.";
        Assert.Equal("The database is locked.", await settings.SaveAsync(sales));
    }

    [Fact]
    public async Task NewDatabaseAndRemovedSourceAreNamed()
    {
        var sales = Repository.Add(1, "Sales");
        var archives = Repository.Add(2, "Archives");
        await Repository.UseAsync(sales, Repository.Models[1]);
        Repository.Models[1].Owner = null;
        Repository.Models[1].Databases = [sales];
        Repository.Models.Add(new EntityFactory().CreateDisplayModel(3, "Stock", archives, [sales]));

        var settings = new DisplaySettingsViewModel(Repository.CreateService());
        await settings.LoadAsync("test", null);
        Assert.Equal(["Its own", "Same as Archives (removed)", "Own settings of Stock"], settings.Items.Select(item => item.Name));
        Assert.False(settings.IsChanged);

        // The other type of database has nothing in common.
        await settings.LoadAsync("other", null);
        Assert.False(settings.HasChoice);
    }

    /// <summary>The same rules, without another thread for the settings. The pages are then ready at once.</summary>
    private class ImmediateService(RepositoryStub repository) : DisplayModelService(repository, new EntityFactory()), IDisplayModelService
    {
        Task<IDisplaySettings?> IDisplayModelService.GetSettingsAsync(IDatabase database) => repository.GetSettingsAsync(database);

        Task IDisplayModelService.SaveSettingsAsync(IDatabase database, IDiagramOptions options, ColumnDisplayEnum columnDisplay) =>
            repository.SaveSettingsAsync(database, new EntityFactory().CreateDisplaySettings(options.Layout, options.ShowTypes, options.Marks, columnDisplay));
    }

    /// <summary>The storage of the display settings, in memory.</summary>
    internal class RepositoryStub : IDisplayModelRepository
    {
        public IList<IDisplayModel> Models { get; set; } = [];
        public Dictionary<int, IDisplaySettings> Settings { get; set; } = [];
        public string? Error { get; set; }

        public IDisplayModelService CreateService() => new ImmediateService(this);

        public IDatabase Add(int id, string name)
        {
            var factory = new EntityFactory();
            var database = factory.CreateDatabase(id, name, null, factory.CreateConnectionSettings("test", null), null, factory.CreateDatabaseStructure([]));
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
    }
}
