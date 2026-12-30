using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.Adapters;
using PersistenceSqlite.Dtos;
using PersistenceSqlite.EF;

namespace PersistenceSqlite;

public class DatabaseStructureRepository : IDatabaseStructureRepository
{
    private ApplicationStorage _storage;
    private IEntityFactory _factory;

    public DatabaseStructureRepository(ApplicationStorage storage, IEntityFactory factory)
    {
        _storage = storage;
        _factory = factory;
    }

    public async Task SaveAsync(IDatabase database, IDatabaseStructure structure, DateTimeOffset analyzedAt,
        CancellationToken cancellationToken)
    {
        await using var context = _storage.OpenContext();
        var dto = await context.Databases.AsSplitQuery().Include(item => item.Schemas).Include(item => item.Readings)
            .Include(item => item.SpecificKinds).FindSavedAsync(database, cancellationToken);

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

    public async Task<IDatabaseStructure?> GetAsync(int databaseId)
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

    public async Task<IDictionary<int, int>> GetTableCountsAsync()
    {
        await using var context = _storage.OpenContext();
        return await context.Databases
            .Where(dto => dto.IsAnalyzed)
            .Select(dto => new { dto.Id, Count = dto.Schemas.SelectMany(schema => schema.Tables).Count() })
            .ToDictionaryAsync(item => item.Id, item => item.Count);
    }
}
