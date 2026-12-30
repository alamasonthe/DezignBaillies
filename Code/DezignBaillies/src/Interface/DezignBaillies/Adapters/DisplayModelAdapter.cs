using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.ViewModels.Databases;

namespace DezignBaillies.Adapters;

/// <summary>Converts the display settings that a database can use into choices.</summary>
public static class DisplayModelAdapter
{
    /// <summary>Name of the database that gives its settings, even after its removal.</summary>
    public static string GetSourceName(IDisplayModel model) => model.Owner is null ? $"{model.Name} (removed)" : model.Name;

    /// <summary>The source may itself use the settings of another database. Its own ones are then different from what it shows.</summary>
    public static DisplaySettingsItemViewModel CreateItem(IDisplayModel model, IDatabase? database) => new()
    {
        Model = model,
        Name = database is not null && model.Owner?.Id == database.Id ? "Its own"
            : model.Owner is null || model.Databases.Any(user => user.Id == model.Owner.Id) ? $"Same as {GetSourceName(model)}"
            : $"Own settings of {model.Name}"
    };
}
