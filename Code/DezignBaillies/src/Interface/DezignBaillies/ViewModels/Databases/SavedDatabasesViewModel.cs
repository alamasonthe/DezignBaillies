using DezignBaillies.Dtos;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Workspace;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.ViewModels.Databases;

/// <summary>The saved databases and the actions on them. The home page and the title bar share them.</summary>
public class SavedDatabasesViewModel(ConnectionsService connections, DatabasesService databases, AnalysisService analysis,
    IDialogService dialogs, IConnectionDialog connectionDialog, ViewModelFactory factory)
{
    private bool _isOpening;

    public ConnectionsService Connections { get; set; } = connections;
    public DatabasesService Databases { get; set; } = databases;
    public AnalysisService Analysis { get; set; } = analysis;

    /// <summary>Gives the database to show. The receiver disposes it.</summary>
    public event Action<WorkspaceViewModel>? Opened;

    /// <summary>The name or the connection of a database was changed.</summary>
    public event Action<IDatabase>? Edited;

    /// <summary>A database now uses other display settings.</summary>
    public event Action<IDatabase>? DisplayChanged;

    /// <summary>Asks the user whether the open page can leave its display settings.</summary>
    public Func<IDatabase, bool> CanChangeDisplay { get; set; } = _ => true;

    public event Action<IDatabase>? Removed;

    /// <summary>The list of the saved databases, or its order, is no longer the same.</summary>
    public event Func<Task>? ListChanged;

    /// <returns>The saved databases with the state of their analysis, or no database and the reason of the failure.</returns>
    public async Task<(IList<DatabaseItemViewModel> Databases, string? Error)> GetDatabasesAsync()
    {
        var (databases, error) = await Databases.TryGetDatabasesAsync();
        foreach (var item in databases)
            item.TakeAnalysis(Analysis);
        return (databases, error);
    }

    #region Open

    public async Task OpenAsync(DatabaseItemViewModel item)
    {
        // Only one database can be opened at a time.
        if (_isOpening)
            return;

        _isOpening = true;
        try
        {
            var workspace = factory.CreateWorkspace(item.Database, item.IsAnalyzed);
            if (await workspace.OpenAsync() is { } error)
            {
                workspace.Dispose();
                dialogs.ShowError("Diagram", $"The diagram for \"{item.Name}\" could not be opened: {error}");
                return;
            }

            Opened?.Invoke(workspace);
            if (await Databases.SaveOpeningAsync(item.Database))
                await NotifyListAsync();
        }
        finally
        {
            _isOpening = false;
        }
    }

    private Task NotifyListAsync() => ListChanged?.Invoke() ?? Task.CompletedTask;

    #endregion

    #region New connection

    /// <summary>Asks for the connection, saves the new database, then reads its structure.</summary>
    public async Task AddAndAnalyzeAsync(DatabaseAnalysisDto item)
    {
        var database = await AddDatabaseAsync(item);
        if (database is null)
            return;

        await NotifyListAsync();
        await Analysis.AnalyzeAsync(database);
    }

    // Returns null when the user cancels or when the database could not be saved.
    private async Task<IDatabase?> AddDatabaseAsync(DatabaseAnalysisDto item)
    {
        try
        {
            var settings = Connections.CreateConnectionSettings(item.ContributionId);
            var naming = await Databases.GetNamingAsync();
            var display = factory.CreateDisplaySettings();
            await display.LoadAsync(item.ContributionId, null);
            var name = Connections.Connect(settings, naming, page => connectionDialog.Show($"New connection - {item.Label}", page, display));
            if (name is null)
                return null;

            var (database, refusal) = await Databases.AddAsync(name, settings);
            if (refusal is not null)
                dialogs.ShowError("New connection", $"The connection '{item.Label}' could not be created: {refusal}");
            else if (display.IsChanged)
                await SaveDisplayAsync(display, database!);

            return database;
        }
        catch (Exception error)
        {
            // The page comes from a module, so any exception is possible.
            dialogs.ShowError("New connection", $"The connection '{item.Label}' could not be created: {error.Message}");
            return null;
        }
    }

    private async Task<bool> SaveDisplayAsync(DisplaySettingsViewModel display, IDatabase database)
    {
        if (await display.SaveAsync(database) is not { } error)
            return true;

        dialogs.ShowError("Display settings", $"The connection \"{database.Name}\" is saved, but its display settings could not be changed: {error}");
        return false;
    }

    #endregion

    #region Edit and remove

    // A running analysis uses the connection, then saves its result under the name of the database.
    private bool CanChange(IDatabase database, string title)
    {
        if (_isOpening)
            return false;
        if (!Analysis.IsRunning(database))
            return true;

        dialogs.ShowMessage(title, $"\"{database.Name}\" is being analyzed. Try again when the analysis ends.");
        return false;
    }

    public async Task EditAsync(IDatabase database)
    {
        var title = "Edit connection";
        if (!CanChange(database, title))
            return;

        bool isDisplayChanged;
        try
        {
            var settings = Connections.GetConnectionSettings(database);
            var display = factory.CreateDisplaySettings();
            await display.LoadAsync(settings.ContributionId, database);
            var naming = await Databases.GetNamingAsync(database);
            var name = Connections.Connect(settings, naming,
                page => connectionDialog.Show($"{title} - {Connections.GetLabel(settings.ContributionId)}", page, display));
            if (name is null)
                return;

            if (await Databases.UpdateAsync(database, name, settings) is { } refusal)
            {
                dialogs.ShowError(title, $"The connection \"{database.Name}\" could not be saved: {refusal}");
                return;
            }

            isDisplayChanged = display.IsChanged && ConfirmDisplay(display, database) && await SaveDisplayAsync(display, database);
        }
        catch (Exception error)
        {
            // The page comes from a module, so any exception is possible.
            dialogs.ShowError(title, $"The connection \"{database.Name}\" could not be edited: {error.Message}");
            return;
        }

        Edited?.Invoke(database);
        if (isDisplayChanged)
            DisplayChanged?.Invoke(database);
        await NotifyListAsync();
    }

    // When the user refuses, only the connection is saved.
    private bool ConfirmDisplay(DisplaySettingsViewModel display, IDatabase database) =>
        (display.GetLossQuestion(database) is not { } question || dialogs.Confirm("Display settings", question, "Continue"))
        && CanChangeDisplay(database);

    public async Task RemoveAsync(IDatabase database)
    {
        var title = "Remove a database";
        if (!CanChange(database, title))
            return;

        var message = $"\"{database.Name}\" will be removed from this application, with its analysis. "
            + "Its perspectives and its favorites are deleted too, except those that other databases share. This cannot be undone. The database itself will not be changed.";
        if (!dialogs.Confirm(title, message, "Remove"))
            return;

        try
        {
            await Databases.RemoveAsync(database);
        }
        catch (Exception error)
        {
            dialogs.ShowError(title, $"\"{database.Name}\" could not be removed: {error.Message}");
            return;
        }

        Removed?.Invoke(database);
        await NotifyListAsync();
    }

    #endregion
}
