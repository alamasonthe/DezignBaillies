using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.Adapters;
using PersistenceSqlite.Dtos;
using PersistenceSqlite.EF;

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
        dto.DisplayModel = dto.OwnDisplayModel = new DisplayModelDto { Name = database.Name };
        context.Databases.Add(dto);
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException error) when (error.IsDuplicate())
        {
            return false;
        }

        database.Id = dto.Id;
        return true;
    }

    public async Task<bool> UpdateAsync(IDatabase database, string name, IConnectionSettings connectionSettings)
    {
        await using var context = _storage.OpenContext();
        var dto = await FindAsync(context.Databases.Include(item => item.OwnDisplayModel), database, CancellationToken.None);
        dto.Name = dto.OwnDisplayModel!.Name = name;
        dto.SetConnectionSettings(connectionSettings, _protection);
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException error) when (error.IsDuplicate())
        {
            return false;
        }

        return true;
    }

    public async Task DeleteAsync(IDatabase database)
    {
        await using var context = _storage.OpenContext();

        await using var transaction = await context.Database.BeginTransactionAsync();

        // The structure is deleted with its database. The perspectives and the favorites stay for the other databases that use them.
        context.Databases.Remove(await FindAsync(context.Databases, database, CancellationToken.None));
        await context.SaveChangesAsync();
        await context.DeleteLostDisplayModelsAsync();
        await transaction.CommitAsync();
    }

    public async Task SaveOpeningAsync(IDatabase database, DateTimeOffset openedAt)
    {
        await using var context = _storage.OpenContext();
        (await FindAsync(context.Databases, database, CancellationToken.None)).LastOpenedAt = openedAt;
        await context.SaveChangesAsync();
    }

    public async Task<IDictionary<int, int>> GetTableCountsAsync()
    {
        await using var context = _storage.OpenContext();
        return await context.Databases
            .Where(dto => dto.IsAnalyzed)
            .Select(dto => new { dto.Id, Count = dto.Schemas.SelectMany(schema => schema.Tables).Count() })
            .ToDictionaryAsync(item => item.Id, item => item.Count);
    }

    public async Task SaveStructureAsync(IDatabase database, IDatabaseStructure structure, DateTimeOffset analyzedAt,
        CancellationToken cancellationToken)
    {
        await using var context = _storage.OpenContext();
        var dto = await FindAsync(context.Databases.AsSplitQuery().Include(item => item.Schemas).Include(item => item.Readings)
            .Include(item => item.SpecificKinds), database, cancellationToken);

        // The previous schemas are deleted with their content, because they no longer belong to the database. The readings and the specific kinds too.
        dto.IsAnalyzed = true;
        dto.LastAnalyzedAt = analyzedAt;
        var adapter = new StructureDtoAdapter();
        dto.Schemas = adapter.ToDtos(structure);
        dto.SpecificKinds = adapter.ToSpecificKinds(structure);
        dto.Readings = structure.Readings
            .Select(item => new StructureReadingDto { Kind = item.Key, State = item.Value.State, Reason = item.Value.Reason })
            .ToList();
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
            .Include(item => item.Schemas).ThenInclude(schema => schema.Tables).ThenInclude(table => table.Indexes).ThenInclude(index => index.Columns)
            .Include(item => item.Schemas).ThenInclude(schema => schema.Tables).ThenInclude(table => table.UniqueConstraints)
                .ThenInclude(constraint => constraint.Columns)
            .Include(item => item.Schemas).ThenInclude(schema => schema.Tables).ThenInclude(table => table.CheckConstraints)
            .Include(item => item.Schemas).ThenInclude(schema => schema.Tables).ThenInclude(table => table.Triggers)
            .Include(item => item.Schemas).ThenInclude(schema => schema.Views).ThenInclude(view => view.Columns)
            .Include(item => item.Schemas).ThenInclude(schema => schema.Views).ThenInclude(view => view.Indexes).ThenInclude(index => index.Columns)
            .Include(item => item.Schemas).ThenInclude(schema => schema.Views).ThenInclude(view => view.Triggers)
            .Include(item => item.Schemas).ThenInclude(schema => schema.Views).ThenInclude(view => view.Dependencies)
            .Include(item => item.Schemas).ThenInclude(schema => schema.StoredProcedures).ThenInclude(procedure => procedure.Parameters)
            .Include(item => item.Schemas).ThenInclude(schema => schema.StoredProcedures).ThenInclude(procedure => procedure.Dependencies)
            .Include(item => item.Schemas).ThenInclude(schema => schema.Functions).ThenInclude(function => function.Dependencies)
            .Include(item => item.Readings)
            .Include(item => item.SpecificKinds).ThenInclude(kind => kind.Objects)
            .SingleOrDefaultAsync(item => item.Id == databaseId && item.IsAnalyzed);

        return dto is null ? null : new StructureAdapter(_factory).ToStructure(dto);
    }

    // The location of the application database may have changed since the database was read.
    private static async Task<DatabaseDto> FindAsync(IQueryable<DatabaseDto> databases, IDatabase database, CancellationToken cancellationToken) =>
        await databases.SingleOrDefaultAsync(item => item.Id == database.Id && item.Name == database.Name, cancellationToken)
            ?? throw new InvalidOperationException("The database is no longer in the application database.");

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
}
