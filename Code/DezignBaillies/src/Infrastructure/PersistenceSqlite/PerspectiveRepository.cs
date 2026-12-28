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
        await CheckDatabaseAsync(context, database);
        var dto = new PerspectiveDto
        {
            DatabaseId = database.Id!.Value,
            Name = perspective.Name,
            Tables = CreateTables(perspective)
        };
        context.Perspectives.Add(dto);
        if (!await SaveAsync(context))
            return false;

        perspective.Id = dto.Id;
        return true;
    }

    public async Task<bool> UpdateAsync(IDatabase database, IPerspective perspective)
    {
        await using var context = _storage.OpenContext();
        await CheckDatabaseAsync(context, database);
        var dto = await context.Perspectives
            .Include(item => item.Tables)
            .FirstOrDefaultAsync(item => item.Id == perspective.Id && item.DatabaseId == database.Id)
            ?? throw new InvalidOperationException("The perspective is no longer in the application database.");

        dto.Name = perspective.Name;
        dto.Tables = CreateTables(perspective);
        return await SaveAsync(context);
    }

    public async Task DeleteAsync(IDatabase database, IPerspective perspective)
    {
        await using var context = _storage.OpenContext();
        await CheckDatabaseAsync(context, database);
        await context.Perspectives
            .Where(item => item.Id == perspective.Id && item.DatabaseId == database.Id)
            .ExecuteDeleteAsync();
    }

    // The location of the application database may have changed since the database was opened.
    private static async Task CheckDatabaseAsync(ApplicationDbContext context, IDatabase database)
    {
        if (!await context.Databases.AnyAsync(item => item.Id == database.Id && item.Name == database.Name))
            throw new InvalidOperationException("The database is no longer in the application database.");
    }

    private static IList<PerspectiveTableDto> CreateTables(IPerspective perspective) => perspective.Tables.Index()
        .Select(table => new PerspectiveTableDto
        {
            Position = table.Index,
            SchemaName = table.Item.SchemaName,
            TableName = table.Item.TableName
        })
        .ToList();

    // Every change is saved in one transaction.
    private static async Task<bool> SaveAsync(ApplicationDbContext context)
    {
        try
        {
            await context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException error) when (error.IsDuplicate())
        {
            return false;
        }
    }
}
