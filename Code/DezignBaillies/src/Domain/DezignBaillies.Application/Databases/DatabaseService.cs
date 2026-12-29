using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Application.Databases;

public class DatabaseService : IDatabaseService
{
    private IDatabaseRepository _repository;
    private IEntityFactory _factory;
    private TimeProvider _time;

    public DatabaseService(IDatabaseRepository repository, IEntityFactory factory, TimeProvider time)
    {
        _repository = repository;
        _factory = factory;
        _time = time;
    }

    public Task<IList<IDatabase>> GetAllAsync() => _repository.GetAllAsync();

    public Task<IDictionary<int, int>> GetTableCountsAsync() => _repository.GetTableCountsAsync();

    public async Task<IDatabaseNaming> GetNamingAsync(IDatabase? edited = null)
    {
        var databases = await _repository.GetAllAsync();
        return new DatabaseNaming(databases
            .Where(database => edited is null || database.Id != edited.Id)
            .Select(database => database.Name)
            .ToList(), edited?.Name);
    }

    public async Task<(IDatabase? Database, string? ErrorMessage)> AddAsync(string name, IConnectionSettings connectionSettings)
    {
        var error = (await GetNamingAsync()).GetError(name);
        if (error is not null)
            return (null, error);

        var database = _factory.CreateDatabase(null, name.Trim(), null, connectionSettings,
            null, _factory.CreateDatabaseStructure([]));
        database.LastOpenedAt = _time.GetUtcNow();

        return await _repository.AddAsync(database)
            ? (database, null)
            : (null, GetDuplicateError(database.Name));
    }

    public async Task<string?> UpdateAsync(IDatabase database, string name, IConnectionSettings connectionSettings)
    {
        var error = (await GetNamingAsync(database)).GetError(name);
        if (error is not null)
            return error;

        name = name.Trim();
        if (!await _repository.UpdateAsync(database, name, connectionSettings))
            return GetDuplicateError(name);

        database.Name = name;
        database.ConnectionSettings = connectionSettings;
        return null;
    }

    public Task RemoveAsync(IDatabase database) => _repository.DeleteAsync(database);

    public async Task SaveOpeningAsync(IDatabase database)
    {
        var openedAt = _time.GetUtcNow();
        await _repository.SaveOpeningAsync(database, openedAt);
        database.LastOpenedAt = openedAt;
    }

    private static string GetDuplicateError(string name) =>
        $"The name '{name}' has just been used by another instance of the application.";
}
