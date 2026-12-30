using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Services;

public class DatabasesService(IApplicationStorage storage, IDatabaseService databases)
{
    /// <returns>The reason why databases cannot be saved, or null when everything is ready.</returns>
    public Task<string?> PrepareStorageAsync()
    {
        // SQLite opens files synchronously, so a slow drive would freeze the window.
        return Task.Run(storage.PrepareAsync);
    }

    public Task<IDatabaseNaming> GetNamingAsync(IDatabase? edited = null) => databases.GetNamingAsync(edited);

    public Task<(IDatabase? Database, string? ErrorMessage)> AddAsync(string name, IConnectionSettings settings)
    {
        // SQLite waits synchronously while the structure of another database is being saved.
        return Task.Run(() => databases.AddAsync(name, settings));
    }

    /// <returns>The reason why the name is refused, or null when the database is saved.</returns>
    public Task<string?> UpdateAsync(IDatabase database, string name, IConnectionSettings settings) =>
        Task.Run(() => databases.UpdateAsync(database, name, settings));

    public Task RemoveAsync(IDatabase database) => Task.Run(() => databases.RemoveAsync(database));

    /// <returns>False when the date could not be saved. It only orders the list, so it is not worth a message.</returns>
    public async Task<bool> SaveOpeningAsync(IDatabase database)
    {
        try
        {
            await Task.Run(() => databases.SaveOpeningAsync(database));
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
