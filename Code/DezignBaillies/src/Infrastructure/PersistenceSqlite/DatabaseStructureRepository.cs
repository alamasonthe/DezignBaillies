using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.Adapters;
using PersistenceSqlite.Dtos;
using PersistenceSqlite.EF;
using PersistenceSqlite.Protection;

namespace PersistenceSqlite;

public class DatabaseStructureRepository : IDatabaseStructureRepository
{
    private ApplicationStorage _storage;
    private IEntityFactory _factory;
    private ITextProtection _protection;

    public DatabaseStructureRepository(ApplicationStorage storage, IEntityFactory factory, ITextProtection protection)
    {
        _storage = storage;
        _factory = factory;
        _protection = protection;
    }

    public async Task SaveAsync(IDatabase database, IDatabaseStructure structure, DateTimeOffset analyzedAt,
        CancellationToken cancellationToken)
    {
        await using var context = _storage.OpenContext();
        var dto = await context.Databases.AsSplitQuery().Include(item => item.Tables).Include(item => item.Views)
            .Include(item => item.StoredProcedures).Include(item => item.Functions).Include(item => item.Readings).Include(item => item.SpecificDatabaseObjectReadings).FindSavedAsync(database, cancellationToken);

        // The previous objects are deleted with their content, because they no longer belong to the database. The readings too.
        dto.IsAnalyzed = true;
        dto.LastAnalyzedAt = analyzedAt;
        var adapter = new StructureDtoAdapter();
        adapter.FillObjects(dto, structure);
        dto.SpecificDatabaseObjectReadings = adapter.ToSpecificDatabaseObjectReadings(structure);
        dto.Readings = structure.Readings
            .Select(item => new StructureReadingDto { Kind = item.Key, State = item.Value.State, Reason = item.Value.Reason })
            .ToList();
        StructureTextProtection.Protect(dto, _protection);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IDatabaseStructure?> GetAsync(int databaseId)
    {
        await using var context = _storage.OpenContext();
        var dto = await context.Databases
            .AsNoTrackingWithIdentityResolution()
            .IncludeStructure()
            .SingleOrDefaultAsync(item => item.Id == databaseId && item.IsAnalyzed);

        if (dto is null)
            return null;

        var textsError = StructureTextProtection.Unprotect(dto, _protection);
        var structure = new StructureAdapter(_factory).ToStructure(dto);
        structure.TextsError = textsError;
        return structure;
    }

    public async Task<IDictionary<int, int>> GetTableCountsAsync()
    {
        await using var context = _storage.OpenContext();
        return await context.Databases
            .Where(dto => dto.IsAnalyzed)
            .Select(dto => new { dto.Id, Count = dto.Tables.Count() })
            .ToDictionaryAsync(item => item.Id, item => item.Count);
    }
}
