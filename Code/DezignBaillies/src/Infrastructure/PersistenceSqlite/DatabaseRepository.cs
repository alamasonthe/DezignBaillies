using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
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
        var dto = await context.Databases.Include(item => item.OwnDisplayModel).FindSavedAsync(database, CancellationToken.None);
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
        context.Databases.Remove(await context.Databases.FindSavedAsync(database, CancellationToken.None));
        await context.SaveChangesAsync();
        await context.DeleteLostDisplayModelsAsync();
        await transaction.CommitAsync();
    }

    public async Task SaveOpeningAsync(IDatabase database, DateTimeOffset openedAt)
    {
        await using var context = _storage.OpenContext();
        (await context.Databases.FindSavedAsync(database, CancellationToken.None)).LastOpenedAt = openedAt;
        await context.SaveChangesAsync();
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
}
