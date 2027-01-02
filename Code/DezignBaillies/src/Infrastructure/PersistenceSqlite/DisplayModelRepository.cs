using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Persistence;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.Adapters;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite;

public class DisplayModelRepository : IDisplayModelRepository
{
    private ApplicationStorage _storage;
    private IEntityFactory _factory;

    public DisplayModelRepository(ApplicationStorage storage, IEntityFactory factory)
    {
        _storage = storage;
        _factory = factory;
    }

    public async Task<IList<IDisplayModel>> GetAllAsync()
    {
        await using var context = _storage.OpenContext();
        var models = await context.DisplayModels.AsNoTracking().ToListAsync();
        var databases = (await context.Databases.AsNoTracking().ToListAsync())
            .Select(dto => (dto.OwnDisplayModelId, dto.DisplayModelId, Database: dto.ToDatabase(_factory, null)))
            .ToList();
        return models
            .Select(model => _factory.CreateDisplayModel(model.Id, model.Name,
                databases.SingleOrDefault(item => item.OwnDisplayModelId == model.Id).Database,
                databases.Where(item => item.DisplayModelId == model.Id).Select(item => item.Database).ToList()))
            .ToList();
    }

    public async Task UseAsync(IDatabase database, IDisplayModel model)
    {
        await using var context = _storage.OpenContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.GetDisplayModelIdAsync(database);
        if (!await context.DisplayModels.AnyAsync(item => item.Id == model.Id))
            throw new InvalidOperationException("The display model is no longer in the application database.");

        await context.Databases.Where(item => item.Id == database.Id)
            .ExecuteUpdateAsync(item => item.SetProperty(dto => dto.DisplayModelId, model.Id));
        await context.DeleteLostDisplayModelsAsync();
        await transaction.CommitAsync();
    }

    public async Task<IDisplaySettings?> GetSettingsAsync(IDatabase database)
    {
        await using var context = _storage.OpenContext();
        var modelId = await context.GetDisplayModelIdAsync(database);
        var settings = (await context.DisplayModels.AsNoTracking().SingleAsync(model => model.Id == modelId)).Settings;
        return settings is null
            ? null
            : _factory.CreateDisplaySettings(settings.Layout, settings.ShowTypes, settings.Marks, settings.ColumnDisplay);
    }

    public async Task SaveSettingsAsync(IDatabase database, IDisplaySettings settings)
    {
        await using var context = _storage.OpenContext();
        var modelId = await context.GetDisplayModelIdAsync(database);
        var model = await context.DisplayModels.SingleAsync(item => item.Id == modelId);
        model.Settings = new DisplaySettingsDto
        {
            Layout = settings.Layout,
            ShowTypes = settings.ShowTypes,
            Marks = [.. settings.Marks],
            ColumnDisplay = settings.ColumnDisplay
        };
        await context.SaveChangesAsync();
    }
}
