using DezignBaillies.Application;
using DezignBaillies.Application.Display;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Persistence;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DisplayModelServiceTests
{
    private EntityFactory Factory { get; set; } = new();

    [Fact]
    public async Task OwnModelComesFirstThenTheOnesOfTheSameType()
    {
        var sales = CreateDatabase(1, "Sales", "TypeA");
        var archives = CreateDatabase(2, "Archives", "TypeA");
        var other = CreateDatabase(3, "Other", "TypeB");
        var repository = new RepositoryStub
        {
            Models =
            [
                Factory.CreateDisplayModel(10, "Other", other, [other]),
                Factory.CreateDisplayModel(11, "Zoo", null, [archives]),
                Factory.CreateDisplayModel(12, "Archives", archives, []),
                Factory.CreateDisplayModel(14, "Stock", CreateDatabase(4, "Stock", "TypeA"), [CreateDatabase(4, "Stock", "TypeA"), CreateDatabase(5, "Copy", "TypeA")]),
                Factory.CreateDisplayModel(13, "Sales", sales, [sales])
            ]
        };

        var service = new DisplayModelService(repository, Factory);

        // The own model of Archives is not proposed, because Archives does not show it.
        Assert.Equal(["Sales", "Stock", "Zoo"], (await service.GetAvailableAsync("TypeA", sales)).Select(model => model.Name));
        Assert.Equal(["Sales", "Stock", "Zoo"], (await service.GetAvailableAsync("TypeA", null)).Select(model => model.Name));
        Assert.Equal([(2, "Zoo"), (5, "Stock")], (await service.GetBorrowedAsync()).Select(item => (item.Key, item.Value.Name)).Order());
        Assert.Equal(["Copy"], await service.GetSharedNamesAsync(CreateDatabase(4, "Stock", "TypeA")));
        Assert.Empty(await service.GetSharedNamesAsync(sales));
    }

    [Fact]
    public void ModelIsLostWithItsLastUserOnlyWhenItsDatabaseWasRemoved()
    {
        var sales = CreateDatabase(1, "Sales", "TypeA");
        var archives = CreateDatabase(2, "Archives", "TypeA");
        var service = new DisplayModelService(new RepositoryStub(), Factory);

        Assert.True(service.IsLostWithout(Factory.CreateDisplayModel(1, "Removed", null, [sales]), sales));
        Assert.False(service.IsLostWithout(Factory.CreateDisplayModel(1, "Removed", null, [sales, archives]), sales));
        Assert.False(service.IsLostWithout(Factory.CreateDisplayModel(1, "Archives", archives, [sales]), sales));
    }

    private IDatabase CreateDatabase(int id, string name, string type) =>
        Factory.CreateDatabase(id, name, null, Factory.CreateConnectionSettings(type, null), null, Factory.CreateDatabaseStructure([]));

    private class RepositoryStub : IDisplayModelRepository
    {
        public IList<IDisplayModel> Models { get; set; } = [];

        public Task<IList<IDisplayModel>> GetAllAsync() => Task.FromResult(Models);
        public Task UseAsync(IDatabase database, IDisplayModel model) => Task.CompletedTask;
        public Task<IDisplaySettings?> GetSettingsAsync(IDatabase database) => throw new NotSupportedException();
        public Task SaveSettingsAsync(IDatabase database, IDisplaySettings settings) => throw new NotSupportedException();
    }
}
