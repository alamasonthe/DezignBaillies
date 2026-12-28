using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.Adapters;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite;

public class DatabaseRepository : IDatabaseRepository
{
    private ApplicationStorage _storage;
    private IEntityFactory _factory;
    private ITextProtection _protection;
    private ILogger _logger;

    public DatabaseRepository(ApplicationStorage storage, IEntityFactory factory, ITextProtection protection, ILogger logger)
    {
        _storage = storage;
        _factory = factory;
        _protection = protection;
        _logger = logger;
    }

    public async Task<IList<IDatabase>> GetAllAsync()
    {
        await using var context = _storage.OpenContext();
        var dtos = await context.Databases.AsNoTracking().ToListAsync();
        return dtos.Select(dto => dto.ToDatabase(_factory, ReadConnectionSettings(dto))).ToList();
    }

    public async Task<bool> AddAsync(IDatabase database)
    {
        await using var context = _storage.OpenContext();
        var dto = database.ToDto(_protection);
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

    // One unreadable connection must not hide the other databases.
    private string? ReadConnectionSettings(DatabaseDto dto)
    {
        if (dto.ProtectedConnectionSettings is null)
            return null;

        var json = _protection.Unprotect(dto.ProtectedConnectionSettings);
        if (json is null)
            _logger.Log(LogLevelEnum.Warning, $"The connection settings of '{dto.Name}' cannot be read. They were saved by another Windows account or on another computer.");

        return json;
    }

    private static bool IsDuplicate(DbUpdateException error)
    {
        var sqliteUniqueConstraint = 2067;
        return error.InnerException is SqliteException sqliteError &&
               sqliteError.SqliteExtendedErrorCode == sqliteUniqueConstraint;
    }
}
