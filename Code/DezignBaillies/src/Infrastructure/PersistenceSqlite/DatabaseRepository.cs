using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.Adapters;

namespace PersistenceSqlite;

public class DatabaseRepository : IDatabaseRepository
{
    private ApplicationStorage _storage;
    private IEntityFactory _factory;

    public DatabaseRepository(ApplicationStorage storage, IEntityFactory factory)
    {
        _storage = storage;
        _factory = factory;
    }

    public async Task<IList<IDatabase>> GetAllAsync()
    {
        await using var context = _storage.OpenContext();
        var dtos = await context.Databases.AsNoTracking().ToListAsync();
        return dtos.Select(dto => dto.ToDatabase(_factory)).ToList();
    }

    public async Task<bool> AddAsync(IDatabase database)
    {
        await using var context = _storage.OpenContext();
        var dto = database.ToDto();
        context.Databases.Add(dto);
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException error) when (IsDuplicate(error))
        {
            return false;
        }

        database.Id = dto.Id;
        return true;
    }

    private static bool IsDuplicate(DbUpdateException error)
    {
        var sqliteUniqueConstraint = 2067;
        return error.InnerException is SqliteException sqliteError &&
               sqliteError.SqliteExtendedErrorCode == sqliteUniqueConstraint;
    }
}
