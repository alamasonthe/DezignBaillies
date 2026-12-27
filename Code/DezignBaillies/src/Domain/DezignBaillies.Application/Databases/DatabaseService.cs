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

    public async Task<string?> AddAsync(string name, IConnectionSettings connectionSettings)
    {
        name = name.Trim();
        if (name.Length == 0)
            return "Enter a name.";

        var database = _factory.CreateDatabase(null, name, null, connectionSettings,
            _factory.CreateDatabaseStructure([]));

        // The repository also refuses a name saved in the meantime by another instance of the application.
        if (await IsNameUsedAsync(name) || !await _repository.AddAsync(database))
            return $"The name '{name}' is already used.";

        return null;
    }

    private async Task<bool> IsNameUsedAsync(string name)
    {
        var databases = await _repository.GetAllAsync();
        return databases.Any(database => string.Equals(database.Name, name, StringComparison.OrdinalIgnoreCase));
    }
}
