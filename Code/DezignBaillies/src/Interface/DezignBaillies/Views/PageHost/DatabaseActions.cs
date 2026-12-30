using System.Windows;
using System.Windows.Controls;
using DezignBaillies.Dtos;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Databases;
using DezignBaillies.ViewModels.Workspace;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.SqlSyntax;
using DezignBaillies.Views.DialogHost;

namespace DezignBaillies.Views.PageHost;

/// <summary>Actions on the saved databases, with their dialogs. The home page and the title bar share them.</summary>
public class DatabaseActions
{
    private bool _isOpening;

    public ConnectionsService Connections { get; set; } = null!;
    public DatabasesService Databases { get; set; } = null!;
    public AnalysisService Analysis { get; set; } = null!;
    public DiagramService Diagrams { get; set; } = null!;
    public IPerspectiveService Perspectives { get; set; } = null!;
    public IDisplayModelService DisplayModels { get; set; } = null!;
    public ISqlSyntaxService Syntaxes { get; set; } = null!;
    public PanelsViewModel Panels { get; set; } = new();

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

    public async Task OpenAsync(DatabaseItemViewModel item, Window window)
    {
        // Only one database can be opened at a time.
        if (_isOpening)
            return;

        _isOpening = true;
        try
        {
            var workspace = new WorkspaceViewModel(item.Database, item.IsAnalyzed, Analysis, Diagrams, Perspectives, DisplayModels)
            {
                Panels = Panels,
                SqlSyntax = Syntaxes.GetSyntax(item.Database)
            };
            if (await workspace.OpenAsync() is { } error)
            {
                workspace.Dispose();
                DialogService.ShowError(window, "Diagram", $"The diagram for \"{item.Name}\" could not be opened: {error}");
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

    /// <summary>Lets the user choose the type of the new database.</summary>
    public ContextMenu CreateConnectionMenu(Func<Window> getWindow)
    {
        var menu = new ContextMenu { Style = (Style)System.Windows.Application.Current.FindResource("App.FlatMenu") };
        foreach (var item in Connections.GetDatabaseAnalyses())
        {
            var menuItem = new MenuItem { Header = item.Label, ToolTip = item.ModuleName };
            menuItem.Click += async (_, _) => await AddAndAnalyzeAsync(item, getWindow());
            menu.Items.Add(menuItem);
        }

        if (menu.Items.Count == 0)
            menu.Items.Add(new MenuItem { Header = "No database modules available", IsEnabled = false });

        return menu;
    }

    /// <summary>Asks for the connection, saves the new database, then reads its structure.</summary>
    public async Task AddAndAnalyzeAsync(DatabaseAnalysisDto item, Window window)
    {
        var database = await AddDatabaseAsync(item, window);
        if (database is null)
            return;

        await NotifyListAsync();
        await Analysis.AnalyzeAsync(database);
    }

    // Returns null when the user cancels or when the database could not be saved.
    private async Task<IDatabase?> AddDatabaseAsync(DatabaseAnalysisDto item, Window owner)
    {
        try
        {
            var settings = Connections.CreateConnectionSettings(item.ContributionId);
            var naming = await Databases.GetNamingAsync();
            var display = new DisplaySettingsViewModel(DisplayModels);
            await display.LoadAsync(item.ContributionId, null);
            var name = Connections.Connect(settings, naming, page => ShowConnectionPage($"New connection - {item.Label}", page, display, owner));
            if (name is null)
                return null;

            var (database, refusal) = await Databases.AddAsync(name, settings);
            if (refusal is not null)
                DialogService.ShowError(owner, "New connection", $"The connection '{item.Label}' could not be created: {refusal}");
            else if (display.IsChanged)
                await SaveDisplayAsync(display, database!, owner);

            return database;
        }
        catch (Exception error)
        {
            // The page comes from a module, so any exception is possible.
            DialogService.ShowError(owner, "New connection", $"The connection '{item.Label}' could not be created: {error.Message}");
            return null;
        }
    }

    // Cancel, Close and a click outside the dialog all return false.
    private static bool ShowConnectionPage(string title, IConnectionPage page, DisplaySettingsViewModel display, Window owner)
    {
        var dialog = new ModalDialog(title, (FrameworkElement)page, "ic_fluent_database_24_regular")
        {
            Owner = owner,
            Width = 560,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            Footer = display.HasChoice ? new DisplaySettingsPanel(display) : null
        };
        return dialog.ShowDialog() == true;
    }

    private static async Task<bool> SaveDisplayAsync(DisplaySettingsViewModel display, IDatabase database, Window window)
    {
        if (await display.SaveAsync(database) is not { } error)
            return true;

        DialogService.ShowError(window, "Display settings", $"The connection \"{database.Name}\" is saved, but its display settings could not be changed: {error}");
        return false;
    }

    #endregion

    #region Edit and remove

    // A running analysis uses the connection, then saves its result under the name of the database.
    private bool CanChange(IDatabase database, string title, Window window)
    {
        if (_isOpening)
            return false;
        if (!Analysis.IsRunning(database))
            return true;

        DialogService.ShowMessage(window, title, $"\"{database.Name}\" is being analyzed. Try again when the analysis ends.");
        return false;
    }

    public async Task EditAsync(IDatabase database, Window window)
    {
        var title = "Edit connection";
        if (!CanChange(database, title, window))
            return;

        bool isDisplayChanged;
        try
        {
            var settings = Connections.GetConnectionSettings(database);
            var display = new DisplaySettingsViewModel(DisplayModels);
            await display.LoadAsync(settings.ContributionId, database);
            var naming = await Databases.GetNamingAsync(database);
            var name = Connections.Connect(settings, naming,
                page => ShowConnectionPage($"{title} - {Connections.GetLabel(settings.ContributionId)}", page, display, window));
            if (name is null)
                return;

            if (await Databases.UpdateAsync(database, name, settings) is { } refusal)
            {
                DialogService.ShowError(window, title, $"The connection \"{database.Name}\" could not be saved: {refusal}");
                return;
            }

            isDisplayChanged = display.IsChanged && ConfirmDisplay(display, database, window) && await SaveDisplayAsync(display, database, window);
        }
        catch (Exception error)
        {
            // The page comes from a module, so any exception is possible.
            DialogService.ShowError(window, title, $"The connection \"{database.Name}\" could not be edited: {error.Message}");
            return;
        }

        Edited?.Invoke(database);
        if (isDisplayChanged)
            DisplayChanged?.Invoke(database);
        await NotifyListAsync();
    }

    // When the user refuses, only the connection is saved.
    private bool ConfirmDisplay(DisplaySettingsViewModel display, IDatabase database, Window window) =>
        (display.GetLossQuestion(database) is not { } question || DialogService.Confirm(window, "Display settings", question, "Continue"))
        && CanChangeDisplay(database);

    public async Task RemoveAsync(IDatabase database, Window window)
    {
        var title = "Remove a database";
        if (!CanChange(database, title, window))
            return;

        var message = $"\"{database.Name}\" will be removed from this application, with its analysis. "
            + "Its perspectives and its favorites are deleted too, except those that other databases share. This cannot be undone. The database itself will not be changed.";
        if (!DialogService.Confirm(window, title, message, "Remove"))
            return;

        try
        {
            await Databases.RemoveAsync(database);
        }
        catch (Exception error)
        {
            DialogService.ShowError(window, title, $"\"{database.Name}\" could not be removed: {error.Message}");
            return;
        }

        Removed?.Invoke(database);
        await NotifyListAsync();
    }

    #endregion
}
