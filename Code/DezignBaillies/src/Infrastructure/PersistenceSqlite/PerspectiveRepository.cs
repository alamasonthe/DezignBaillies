using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.Dtos;
using PersistenceSqlite.EF;

namespace PersistenceSqlite;

public class PerspectiveRepository : IPerspectiveRepository
{
    private ApplicationStorage _storage;
    private IEntityFactory _factory;

    public PerspectiveRepository(ApplicationStorage storage, IEntityFactory factory)
    {
        _storage = storage;
        _factory = factory;
    }

    public async Task<IList<IPerspective>> GetAllAsync(IDatabase database)
    {
        await using var context = _storage.OpenContext();
        var dtos = await context.Perspectives
            .AsNoTracking()
            .Include(dto => dto.Tables)
            .Where(dto => dto.DatabaseId == database.Id)
            .ToListAsync();
        return dtos
            .Select(dto => _factory.CreatePerspective(dto.Id, dto.Name,
                dto.Tables.OrderBy(table => table.Position).Select(table => (table.SchemaName, table.TableName)).ToList()))
            .ToList();
    }

    public async Task<bool> AddAsync(IDatabase database, IPerspective perspective)
    {
        await using var context = _storage.OpenContext();

        // The location of the application database may have changed since the database was opened.
        if (!await context.Databases.AnyAsync(item => item.Id == database.Id && item.Name == database.Name))
            throw new InvalidOperationException("The database is no longer in the application database.");

        var dto = new PerspectiveDto
        {
            DatabaseId = database.Id!.Value,
            Name = perspective.Name,
            Tables = perspective.Tables.Index().Select(table => new PerspectiveTableDto
            {
                Position = table.Index,
                SchemaName = table.Item.SchemaName,
                TableName = table.Item.TableName
            }).ToList()
        };
        context.Perspectives.Add(dto);
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException error) when (error.IsDuplicate())
        {
            return false;
        }

        perspective.Id = dto.Id;
        return true;
    }
}
