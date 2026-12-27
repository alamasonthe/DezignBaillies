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

    public async Task<IDictionary<int, int>> GetTableCountsAsync()
    {
        await using var context = _storage.OpenContext();
        return await context.Databases
            .Where(dto => dto.IsAnalyzed)
            .Select(dto => new { dto.Id, Count = dto.Schemas.SelectMany(schema => schema.Tables).Count() })
            .ToDictionaryAsync(item => item.Id, item => item.Count);
    }

    public async Task SaveStructureAsync(IDatabase database, IDatabaseStructure structure, CancellationToken cancellationToken)
    {
        await using var context = _storage.OpenContext();

        // The location of the application database may have changed during the analysis.
        var dto = await context.Databases
            .SingleOrDefaultAsync(item => item.Id == database.Id && item.Name == database.Name, cancellationToken)
            ?? throw new InvalidOperationException("The database is no longer in the application database.");

        dto.IsAnalyzed = true;
        dto.Schemas = new StructureDtoAdapter().ToDtos(structure);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IDatabaseStructure?> GetStructureAsync(int databaseId)
    {
        await using var context = _storage.OpenContext();
        var dto = await context.Databases
            .AsNoTrackingWithIdentityResolution()
            .AsSplitQuery()
            .Include(item => item.Schemas).ThenInclude(schema => schema.Tables).ThenInclude(table => table.Columns)
            .Include(item => item.Schemas).ThenInclude(schema => schema.Tables).ThenInclude(table => table.ForeignKeys)
                .ThenInclude(foreignKey => foreignKey.ColumnPairs)
            .SingleOrDefaultAsync(item => item.Id == databaseId && item.IsAnalyzed);

        return dto is null ? null : new StructureAdapter(_factory).ToStructure(dto.Schemas);
    }

    private static bool IsDuplicate(DbUpdateException error)
    {
        var sqliteUniqueConstraint = 2067;
        return error.InnerException is SqliteException sqliteError &&
               sqliteError.SqliteExtendedErrorCode == sqliteUniqueConstraint;
    }
}
