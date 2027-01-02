using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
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
        var modelId = await context.GetDisplayModelIdAsync(database);
        var dtos = await context.Perspectives
            .AsNoTracking()
            .Include(dto => dto.Tables)
            .Include(dto => dto.FavoriteColumns)
            .AsSplitQuery()
            .Where(dto => dto.DisplayModelId == modelId)
            .ToListAsync();
        return dtos
            .Select(dto => _factory.CreatePerspective(dto.Id, dto.Name,
                dto.Tables.OrderBy(table => table.Position).Select(table => (table.SchemaName, table.TableName)).ToList(),
                dto.FavoriteColumns.Select(column => (column.SchemaName, column.TableName, column.ColumnName)).ToHashSet()))
            .ToList();
    }

    public async Task<bool> AddAsync(IDatabase database, IPerspective perspective)
    {
        await using var context = _storage.OpenContext();
        var dto = new PerspectiveDto
        {
            DisplayModelId = await context.GetDisplayModelIdAsync(database),
            Name = perspective.Name,
            Tables = CreateTables(perspective),
            FavoriteColumns = CreateFavorites(perspective)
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
        var modelId = await context.GetDisplayModelIdAsync(database);
        var dto = await context.Perspectives
            .Include(item => item.Tables)
            .Include(item => item.FavoriteColumns)
            .AsSplitQuery()
            .FirstOrDefaultAsync(item => item.Id == perspective.Id && item.DisplayModelId == modelId)
            ?? throw new InvalidOperationException("The perspective is no longer in the application database.");

        dto.Name = perspective.Name;
        dto.Tables = CreateTables(perspective);
        dto.FavoriteColumns = CreateFavorites(perspective);
        return await SaveAsync(context);
    }

    public async Task AddFavoriteAsync(IDatabase database, IPerspective perspective, (string? SchemaName, string TableName, string ColumnName) column)
    {
        await using var context = await OpenContextAsync(database, perspective);
        var dto = CreateFavorite(column);
        dto.PerspectiveId = perspective.Id!.Value;
        context.PerspectiveFavoriteColumns.Add(dto);

        // Another instance of the application may have just saved the same favorite.
        await SaveAsync(context);
    }

    public async Task RemoveFavoriteAsync(IDatabase database, IPerspective perspective, (string? SchemaName, string TableName, string ColumnName) column)
    {
        await using var context = await OpenContextAsync(database, perspective);
        await context.PerspectiveFavoriteColumns
            .Where(dto => dto.PerspectiveId == perspective.Id && dto.SchemaName == column.SchemaName
                && dto.TableName == column.TableName && dto.ColumnName == column.ColumnName)
            .ExecuteDeleteAsync();
    }

    private async Task<ApplicationDbContext> OpenContextAsync(IDatabase database, IPerspective perspective)
    {
        var context = _storage.OpenContext();
        try
        {
            var modelId = await context.GetDisplayModelIdAsync(database);
            if (!await context.Perspectives.AnyAsync(item => item.Id == perspective.Id && item.DisplayModelId == modelId))
                throw new InvalidOperationException("The perspective is no longer in the application database.");
            return context;
        }
        catch
        {
            await context.DisposeAsync();
            throw;
        }
    }

    public async Task DeleteAsync(IDatabase database, IPerspective perspective)
    {
        await using var context = _storage.OpenContext();
        var modelId = await context.GetDisplayModelIdAsync(database);
        await context.Perspectives
            .Where(item => item.Id == perspective.Id && item.DisplayModelId == modelId)
            .ExecuteDeleteAsync();
    }

    private static IList<PerspectiveTableDto> CreateTables(IPerspective perspective) => perspective.Tables.Index()
        .Select(table => new PerspectiveTableDto
        {
            Position = table.Index,
            SchemaName = table.Item.SchemaName,
            TableName = table.Item.TableName
        })
        .ToList();

    private static IList<PerspectiveFavoriteColumnDto> CreateFavorites(IPerspective perspective) =>
        perspective.FavoriteColumns.Select(CreateFavorite).ToList();

    private static PerspectiveFavoriteColumnDto CreateFavorite((string? SchemaName, string TableName, string ColumnName) column) =>
        new() { SchemaName = column.SchemaName, TableName = column.TableName, ColumnName = column.ColumnName };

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
