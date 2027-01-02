using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.Dtos;
using PersistenceSqlite.EF;

namespace PersistenceSqlite;

public class FavoriteRepository : IFavoriteRepository
{
    private ApplicationStorage _storage;

    public FavoriteRepository(ApplicationStorage storage)
    {
        _storage = storage;
    }

    public async Task<ISet<(string? SchemaName, string TableName, string ColumnName)>> GetAllAsync(IDatabase database)
    {
        await using var context = _storage.OpenContext();
        var modelId = await context.GetDisplayModelIdAsync(database);
        var dtos = await context.FavoriteColumns.AsNoTracking().Where(dto => dto.DisplayModelId == modelId).ToListAsync();
        return dtos.Select(dto => (dto.SchemaName, dto.TableName, dto.ColumnName)).ToHashSet();
    }

    public async Task AddAsync(IDatabase database, (string? SchemaName, string TableName, string ColumnName) column)
    {
        await using var context = _storage.OpenContext();
        context.FavoriteColumns.Add(new FavoriteColumnDto
        {
            DisplayModelId = await context.GetDisplayModelIdAsync(database),
            SchemaName = column.SchemaName,
            TableName = column.TableName,
            ColumnName = column.ColumnName
        });
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException error) when (error.IsDuplicate())
        {
            // Another instance of the application has just saved the same favorite.
        }
    }

    public async Task RemoveAsync(IDatabase database, (string? SchemaName, string TableName, string ColumnName) column)
    {
        await using var context = _storage.OpenContext();
        var modelId = await context.GetDisplayModelIdAsync(database);
        await context.FavoriteColumns
            .Where(dto => dto.DisplayModelId == modelId && dto.SchemaName == column.SchemaName
                && dto.TableName == column.TableName && dto.ColumnName == column.ColumnName)
            .ExecuteDeleteAsync();
    }
}
