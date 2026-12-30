using DezignBaillies.Application;
using DezignBaillies.Application.Databases;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;

namespace TestSupport;

public class DatabaseServiceStub : IApplicationStorage, IDatabaseService
{
    public string? StorageError { get; set; }
    public IList<IDatabase> Databases { get; set; } = [];

    public void Add(string name, string? contributionId, DateTimeOffset? lastAnalyzedAt = null)
    {
        var factory = new EntityFactory();
        var settings = contributionId is null ? null : factory.CreateConnectionSettings(contributionId, "{}");
        Databases.Add(factory.CreateDatabase(Databases.Count + 1, name, null, settings, lastAnalyzedAt));
    }

    public Task<string?> PrepareAsync() => Task.FromResult(StorageError);
    public Task<IList<IDatabase>> GetAllAsync() => Task.FromResult(Databases);
    public Task<IDatabaseNaming> GetNamingAsync(IDatabase? edited = null) => throw new NotSupportedException();
    public Task<string?> UpdateAsync(IDatabase database, string name, IConnectionSettings connectionSettings) => throw new NotSupportedException();
    public Task RemoveAsync(IDatabase database) => throw new NotSupportedException();
    public Task SaveOpeningAsync(IDatabase database)
    {
        database.LastOpenedAt = DateTimeOffset.UtcNow;
        return Task.CompletedTask;
    }
    public Task<(IDatabase? Database, string? ErrorMessage)> AddAsync(string name, IConnectionSettings connectionSettings) =>
        throw new NotSupportedException();
}
