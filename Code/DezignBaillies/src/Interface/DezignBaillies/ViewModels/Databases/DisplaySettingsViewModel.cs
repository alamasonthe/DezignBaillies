using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.ViewModels.Databases;

/// <summary>The display settings that a database can use: its own ones, or the same as another database. Nothing changes before <see cref="SaveAsync"/>.</summary>
public class DisplaySettingsViewModel(IDisplayModelService models)
{
    private DisplaySettingsItemViewModel? _current;

    public IList<DisplaySettingsItemViewModel> Items { get; set; } = [];

    /// <summary>The choice of the user.</summary>
    public DisplaySettingsItemViewModel? Selected { get; set; }

    /// <summary>Without another database of the same type, there is nothing to choose.</summary>
    public bool HasChoice => Items.Count > 1;

    public bool IsChanged => Selected is not null && Selected != _current;

    /// <param name="contributionId">Type of the database.</param>
    /// <param name="database">The database, or null for a new one.</param>
    public async Task LoadAsync(string contributionId, IDatabase? database)
    {
        Items = (await models.GetAvailableAsync(contributionId, database)).Select(model => CreateItem(model, database)).ToList();
        if (database is null)
            Items.Insert(0, new DisplaySettingsItemViewModel { Name = "Its own" });
        Selected = _current = Items.FirstOrDefault(item => database is null || item.Model!.Databases.Any(user => user.Id == database.Id));
    }

    /// <returns>What the user loses with this choice, or null.</returns>
    public string? GetLossQuestion(IDatabase database) => IsChanged && _current?.Model is { } model && models.IsLostWithout(model, database)
        ? $"The database \"{model.Name}\" was removed, and only \"{database.Name}\" still uses its perspectives and its favorites. They will be deleted. Do you want to continue?"
        : null;

    /// <returns>The reason of the failure, or null when the database uses the chosen settings.</returns>
    public async Task<string?> SaveAsync(IDatabase database)
    {
        try
        {
            await models.UseAsync(database, Selected!.Model!);
            return null;
        }
        catch (Exception error)
        {
            // Entity Framework reports a storage problem with several types of exception.
            return error.Message;
        }
    }

    /// <summary>Name of the database that gives its settings, even after its removal.</summary>
    public static string GetSourceName(IDisplayModel model) => model.Owner is null ? $"{model.Name} (removed)" : model.Name;

    // The source may itself use the settings of another database. Its own ones are then different from what it shows.
    private static DisplaySettingsItemViewModel CreateItem(IDisplayModel model, IDatabase? database) => new()
    {
        Model = model,
        Name = database is not null && model.Owner?.Id == database.Id ? "Its own"
            : model.Owner is null || model.Databases.Any(user => user.Id == model.Owner.Id) ? $"Same as {GetSourceName(model)}"
            : $"Own settings of {model.Name}"
    };
}
