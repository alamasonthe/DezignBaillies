using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Application.Databases;

public class DatabaseService : IDatabaseService
{
    private IDatabaseRepository _repository;
    private IEntityFactory _factory;

    public DatabaseService(IDatabaseRepository repository, IEntityFactory factory)
    {
        _repository = repository;
        _factory = factory;
    }

    public Task<IList<IDatabase>> GetAllAsync() => _repository.GetAllAsync();

    public Task<IDictionary<int, int>> GetTableCountsAsync() => _repository.GetTableCountsAsync();

    public async Task<IDatabaseNaming> GetNamingAsync()
    {
        var databases = await _repository.GetAllAsync();
        return new DatabaseNaming(databases.Select(database => database.Name).ToList());
    }

    public async Task<(IDatabase? Database, string? ErrorMessage)> AddAsync(string name, IConnectionSettings connectionSettings)
    {
        var error = (await GetNamingAsync()).GetError(name);
        if (error is not null)
            return (null, error);

        var database = _factory.CreateDatabase(null, name.Trim(), null, connectionSettings,
            null, _factory.CreateDatabaseStructure([]));

        return await _repository.AddAsync(database)
            ? (database, null)
            : (null, $"The name '{database.Name}' has just been used by another instance of the application.");
    }
}
