using System.ComponentModel;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Services;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>The favorite columns, of the database and of the perspective, and their marks in the diagram. A click on a mark changes and saves it.</summary>
public class FavoriteMarksViewModel : INotifyPropertyChanged
{
    private IDatabase _database;
    private DiagramSelectionViewModel _selection;
    private DiagramOptionsViewModel _options;
    private DiagramViewModel _diagram;
    private DiagramService _diagrams;
    private HashSet<(IPerspective? Perspective, (string? SchemaName, string TableName, string ColumnName) Column)> _savingMarks = [];

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The columns of the diagram depend on the mark that has just changed. Gives the table of this mark.</summary>
    public event Action<string>? DiagramRequested;

    /// <summary>Gives the reason why the favorites cannot be read or saved.</summary>
    public event Action<string>? Failed;

    public FavoriteMarksViewModel(IDatabase database, DiagramSelectionViewModel selection, DiagramOptionsViewModel options, DiagramViewModel diagram,
        DiagramService diagrams)
    {
        _database = database;
        _selection = selection;
        _options = options;
        _diagram = diagram;
        _diagrams = diagrams;
        _diagram.MarkClicked += Toggle;
    }

    /// <summary>The favorite columns of the database, or null when they are not known.</summary>
    public ISet<(string? SchemaName, string TableName, string ColumnName)>? Columns { get; set; }

    /// <summary>The favorites are chosen where they matter, if the viewer can show them. The choice of the option stays.</summary>
    public bool CanShowFavorites => CanMark && Columns is not null;

    /// <summary>The favorites of a perspective need a perspective, shown or being edited. The choice of the option stays.</summary>
    public bool CanShowPerspectiveFavorites => CanMark && _selection.HasPerspective;

    /// <summary>Reads the favorites once. They are kept by name, so a new analysis does not change them. After a failure, there is no star until the next reading.</summary>
    public async Task LoadAsync()
    {
        if (Columns is not null)
            return;

        var (favorites, error) = await _diagrams.LoadFavoritesAsync(_database);
        Columns = favorites;
        if (error is not null)
            Failed?.Invoke($"The favorites could not be read: {error}");
    }

    /// <summary>Reads the favorites again, because the database now uses other ones.</summary>
    public Task RenewAsync()
    {
        Columns = null;
        return LoadAsync();
    }

    // The marks need rows that depend on the choices of the user, and a viewer that can show them.
    private bool CanMark => _selection.HasSelection && _diagram.Viewer is null or IMarkableViewer
        && _options.ColumnDisplay.Display is not (DiagramColumnDisplayEnum.Keys or DiagramColumnDisplayEnum.None);

    // The columns that have a mark, in the diagram shown at this moment.
    private ISet<(string? SchemaName, string TableName, string ColumnName)>? GetMarkedColumns(DiagramColumnMarkEnum mark) =>
        mark == DiagramColumnMarkEnum.Favorite ? Columns : _selection.Perspectives.GetFavorites(_diagram.Item)?.FavoriteColumns;

    // The mark changes at once. It comes back when the change cannot be saved.
    private async void Toggle(DiagramColumnMarkEnum mark, string columnId)
    {
        if (!_diagram.ShownRequest!.GetColumnNames().TryGetValue(columnId, out var column) || GetMarkedColumns(mark) is not { } markedColumns)
            return;

        // The perspective may have changed since the diagram on the screen was requested.
        var isOfPerspective = mark == DiagramColumnMarkEnum.PerspectiveFavorite;
        if (isOfPerspective && !_selection.Perspectives.GetFavorites(_diagram.Item)!.Value.Tables.Contains((column.SchemaName, column.TableName)))
            return;

        // The favorites of the perspective being edited are saved with it.
        var isMarked = !markedColumns.Contains(column);
        if (isOfPerspective && _selection.Perspectives.IsEditing)
        {
            _selection.Perspectives.MarkFavorite(column, isMarked);
            RefreshMarks();
        }
        else if (!await SaveMarkAsync(isOfPerspective ? ((PerspectiveItemViewModel)_diagram.Item!).Perspective : null, column, isMarked, markedColumns))
            return;

        // The shown columns may depend on this mark. Otherwise, the diagram stays.
        if (_selection.HasSelection && _options.ColumnDisplay.Display != DiagramColumnDisplayEnum.All)
            DiagramRequested?.Invoke(_selection.Tables.Items.FirstOrDefault(item => (item.Table.SchemaName, item.Table.Name) == (column.SchemaName, column.TableName))?.Id ?? "");
    }

    /// <returns>False when the same mark is already being saved.</returns>
    private async Task<bool> SaveMarkAsync(IPerspective? perspective, (string? SchemaName, string TableName, string ColumnName) column, bool isMarked,
        ISet<(string? SchemaName, string TableName, string ColumnName)> markedColumns)
    {
        if (!_savingMarks.Add((perspective, column)))
            return false;

        void Mark(bool value)
        {
            if (value)
                markedColumns.Add(column);
            else
                markedColumns.Remove(column);
            RefreshMarks();
        }

        Mark(isMarked);
        var error = perspective is null
            ? await _diagrams.SaveFavoriteAsync(_database, column, isMarked)
            : await _selection.Perspectives.SaveFavoriteAsync(perspective, column, isMarked);
        _savingMarks.Remove((perspective, column));
        if (error is not null)
        {
            Mark(!isMarked);
            Failed?.Invoke($"The favorites{(perspective is null ? "" : $" of the perspective \"{perspective.Name}\"")} could not be saved: {error}");
        }

        return true;
    }

    /// <summary>Updates the marks of the diagram on the screen. A favorite may have changed since its content was prepared.</summary>
    public void RefreshMarks()
    {
        if (_diagram.Current is null)
            return;

        var request = _diagram.ShownRequest!;
        var names = request.GetColumnNames();
        var marks = request.Content.ColumnMarks;
        foreach (var (mark, columns) in marks)
        {
            if (GetMarkedColumns(mark) is not { } markedColumns)
                continue;

            foreach (var id in columns.Keys.ToList())
                columns[id] = markedColumns.Contains(names[id]);
        }

        if (_diagram.Viewer is IMarkableViewer viewer)
            viewer.ColumnMarks = request.GetShownMarks().ToDictionary(mark => mark, mark => marks[mark]);
    }

    /// <summary>Refreshes every property on the screen.</summary>
    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
}
