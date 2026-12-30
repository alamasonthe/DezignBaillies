using System.ComponentModel;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Services;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>
/// An opened database: its tables, its views, its stored procedures, its perspectives, and the diagram of the whole database,
/// of one table and its neighbors, of the tables of a view or a stored procedure, or of a perspective.
/// A large database opens without diagram, until the user chooses what to show.
/// Both are renewed after each analysis, even one started from another page.
/// </summary>
public sealed class WorkspaceViewModel : INotifyPropertyChanged, IDisposable
{
    private IDatabase _database;
    private AnalysisService _analysis;
    private DiagramService _diagrams;
    private bool _isAnalyzed;
    private int _lastLoading;

    private ISet<(string SchemaName, string TableName, string ColumnName)>? _favorites;
    private HashSet<(IPerspective? Perspective, (string SchemaName, string TableName, string ColumnName) Column)> _savingMarks = [];
    private bool _isClosed;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gives the reason why a new diagram cannot be shown.</summary>
    public event Action<string>? DiagramFailed;

    /// <summary>The user starts to drag a table of the diagram.</summary>
    public event Action<TableItemViewModel>? TableDragged;

    public WorkspaceViewModel(IDatabase database, bool isAnalyzed, AnalysisService analysis, DiagramService diagrams,
        DiagramSelectionViewModel selection, DiagramOptionsViewModel options, DiagramViewModel diagram)
    {
        _database = database;
        _isAnalyzed = isAnalyzed;
        _analysis = analysis;
        _diagrams = diagrams;
        Selection = selection;
        Selection.Changed += NotifyChange;
        Selection.DiagramRequested += ShowSelection;
        Selection.Failed += Fail;
        Selection.Perspectives.SelectionChanged += FollowEditedTables;
        Options = options;
        Options.Changed += NotifyChange;
        Options.DiagramRequested += () => ShowSelection();
        Options.Failed += Fail;
        Diagram = diagram;
        Diagram.Changed += NotifyChange;
        Diagram.Shown += FollowShownDiagram;
        Diagram.Failed += ReturnToShownDiagram;
        Diagram.TableClicked += ToggleTable;
        Diagram.TableDragged += DragTable;
        Diagram.MarkClicked += ToggleMark;
        _analysis.Started += ShowStart;
        _analysis.Completed += RenewStructure;
    }

    public int? DatabaseId => _database.Id;

    public string Name => _database.Name;

    /// <summary>Takes the name and the connection that the user has just changed. The next analysis uses them.</summary>
    public void TakeConnection(IDatabase edited)
    {
        _database.Name = edited.Name;
        _database.ConnectionSettings = edited.ConnectionSettings;
        NotifyChange();
    }

    /// <summary>Name of the database and, when its structure is known, its total number of tables.</summary>
    public string Title => Selection.HasStructure ? $"{Name} ({Selection.Tables.Items.Count})" : Name;

    /// <summary>The tables, the views, the stored procedures, the functions and the perspectives, and what the user chose in them.</summary>
    public DiagramSelectionViewModel Selection { get; set; }

    /// <summary>The SQL dialect of the database, or null.</summary>
    public ISqlSyntax? SqlSyntax { get; set; }

    /// <summary>State of the panels around the diagram.</summary>
    public PanelsViewModel Panels { get; set; } = new();

    /// <summary>How the diagram looks.</summary>
    public DiagramOptionsViewModel Options { get; set; }

    /// <summary>The diagram on the screen.</summary>
    public DiagramViewModel Diagram { get; set; }

    public bool CanAnalyze => !_analysis.IsRunning(_database);

    private string SelectionName => Selection.Item?.Name ?? Name;

    #region Options

    /// <summary>The favorites are chosen where they matter, if the viewer can show them. The choice of the option stays.</summary>
    public bool CanShowFavorites => CanMark && _favorites is not null;

    /// <summary>The favorites of a perspective need a perspective, shown or being edited. The choice of the option stays.</summary>
    public bool CanShowPerspectiveFavorites => CanMark && Selection.HasPerspective;

    /// <summary>
    /// Takes the perspectives, the favorites and the look that the database now uses. What the user explored stays, but an edited perspective is forgotten.
    /// </summary>
    public async Task RenewDisplayAsync()
    {
        if (Selection.Perspectives.IsEditing)
            Selection.Perspectives.Cancel();
        await Selection.Perspectives.LoadAsync();
        _favorites = null;
        await LoadFavoritesAsync();

        // Without analysis, the look is read with the first structure.
        if (Selection.Structure is null || _isClosed)
            return;

        await Options.LoadAsync();
        if (_isClosed)
            return;

        if (Selection.Item is PerspectiveItemViewModel)
            Selection.ShowOpening();
        else if (Selection.HasSelection)
            ShowSelection("", true);
        NotifyChange();
    }

    #endregion

    #region Marks

    // The marks need rows that depend on the choices of the user, and a viewer that can show them.
    private bool CanMark => Selection.HasSelection && Diagram.Viewer is null or IMarkableViewer
        && Options.ColumnDisplay.Display is not (ColumnDisplayEnum.Keys or ColumnDisplayEnum.None);

    // The columns that have a mark, in the diagram shown at this moment.
    private ISet<(string SchemaName, string TableName, string ColumnName)>? GetMarkedColumns(ColumnMarkEnum mark) =>
        mark == ColumnMarkEnum.Favorite ? _favorites : Selection.Perspectives.GetFavorites(Diagram.Item)?.FavoriteColumns;

    // The mark changes at once. It comes back when the change cannot be saved.
    private async void ToggleMark(ColumnMarkEnum mark, string columnId)
    {
        if (!Diagram.ShownRequest!.GetColumnNames().TryGetValue(columnId, out var column) || GetMarkedColumns(mark) is not { } markedColumns)
            return;

        // The perspective may have changed since the diagram on the screen was requested.
        var isOfPerspective = mark == ColumnMarkEnum.PerspectiveFavorite;
        if (isOfPerspective && !Selection.Perspectives.GetFavorites(Diagram.Item)!.Value.Tables.Contains((column.SchemaName, column.TableName)))
            return;

        // The favorites of the perspective being edited are saved with it.
        var isMarked = !markedColumns.Contains(column);
        if (isOfPerspective && Selection.Perspectives.IsEditing)
        {
            Selection.Perspectives.MarkFavorite(column, isMarked);
            RefreshMarks();
        }
        else if (!await SaveMarkAsync(isOfPerspective ? ((PerspectiveItemViewModel)Diagram.Item!).Perspective : null, column, isMarked, markedColumns))
            return;

        // The shown columns may depend on this mark. Otherwise, the diagram stays.
        if (!_isClosed && Selection.HasSelection && Options.ColumnDisplay.Display != ColumnDisplayEnum.All)
            ShowSelection(Selection.Tables.Items.FirstOrDefault(item => (item.Table.SchemaName, item.Table.Name) == (column.SchemaName, column.TableName))?.Id ?? "", true);
    }

    /// <returns>False when the same mark is already being saved.</returns>
    private async Task<bool> SaveMarkAsync(IPerspective? perspective, (string SchemaName, string TableName, string ColumnName) column, bool isMarked,
        ISet<(string SchemaName, string TableName, string ColumnName)> markedColumns)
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
            : await Selection.Perspectives.SaveFavoriteAsync(perspective, column, isMarked);
        _savingMarks.Remove((perspective, column));
        if (error is not null)
        {
            Mark(!isMarked);
            DiagramFailed?.Invoke($"The favorites{(perspective is null ? "" : $" of the perspective \"{perspective.Name}\"")} could not be saved: {error}");
        }

        return true;
    }

    // A favorite may have changed since the content was prepared.
    private void RefreshMarks()
    {
        if (Diagram.Current is null)
            return;

        var request = Diagram.ShownRequest!;
        var names = request.GetColumnNames();
        var marks = request.Content.ColumnMarks;
        foreach (var (mark, columns) in marks)
        {
            if (GetMarkedColumns(mark) is not { } markedColumns)
                continue;

            foreach (var id in columns.Keys.ToList())
                columns[id] = markedColumns.Contains(names[id]);
        }

        if (Diagram.Viewer is IMarkableViewer viewer)
            viewer.ColumnMarks = request.GetShownMarks().ToDictionary(mark => mark, mark => marks[mark]);
    }

    // The tables that have the marks of the perspective change with the edition, even when the diagram contains the same tables.
    private void FollowMarkedTables()
    {
        if (!Selection.HasSelection || Diagram.LastRequest is not { } requested || requested.Structure != Selection.Structure)
            return;

        var request = CreateRequest();
        if (request.HasSameDrawing(requested) && request.HasSameMarkedColumns(requested))
            RefreshMarks();
        else
            // The rows may become wider, so the last table of the list stays in place.
            ShowSelection(Selection.Perspectives.Tables.LastOrDefault()?.Table?.Id ?? "", true);
    }

    // They are kept by name, so a new analysis does not change them. After a failure, there is no star until the next reading.
    private async Task LoadFavoritesAsync()
    {
        if (_favorites is not null)
            return;

        var (favorites, error) = await _diagrams.LoadFavoritesAsync(_database);
        _favorites = favorites;
        if (error is not null)
            DiagramFailed?.Invoke($"The favorites could not be read: {error}");
    }

    #endregion

    #region Selection

    private void FollowEditedTables()
    {
        Selection.FollowEditedTables();
        FollowMarkedTables();
        ShowSelectedTables();
    }

    private void ToggleTable(string tableId)
    {
        // The diagram on the screen may no longer match the choice of the user, for example after an analysis.
        if (Selection.Exploration is { } exploration && Diagram.Exploration?.StartTables.SequenceEqual(exploration.StartTables) == true)
            Selection.Toggle(tableId);
    }

    private void DragTable(string tableId)
    {
        // The ids of an older structure may belong to other tables.
        if (Diagram.ShownRequest?.Structure == Selection.Structure && Selection.Perspectives.IsEditing
            && Selection.Tables.Items.FirstOrDefault(item => item.Id == tableId) is { } table)
            TableDragged?.Invoke(table);
    }

    // The diagram outlines the tables of the perspective being edited.
    private void ShowSelectedTables()
    {
        if (Diagram.Viewer is IExplorableViewer viewer && Diagram.ShownRequest?.Structure == Selection.Structure)
            viewer.SelectedTables = Selection.Perspectives.IsEditing ? Selection.Perspectives.Tables.Select(item => item.Table?.Id).OfType<string>().ToList() : null;
    }

    // Without anything to draw, only the chosen object stays, for its SQL text.
    private async void ShowSelection(string? changedTableId = null, bool canKeepDiagram = false)
    {
        if (!Selection.HasSelection)
        {
            Diagram.Clear(Selection.Item);
            return;
        }

        var name = SelectionName;
        if (await Diagram.ShowAsync(CreateRequest(), name, changedTableId, canKeepDiagram) is { } error)
            Fail($"The diagram for \"{name}\" could not be shown: {error}");
    }

    private void Fail(string message) => DiagramFailed?.Invoke(message);

    #endregion

    /// <summary>Text shown in place of the diagram.</summary>
    public string Message
    {
        get
        {
            if (Diagram.Current is not null)
                return "";
            if (!CanAnalyze)
                return "The database is being analyzed...";

            if (Selection.HasSelection)
                return "The diagram is being generated...";
            if (Diagram.SqlSource is { HasTables: false } source)
                return source.Notice!;
            if (Selection.Structure is not null)
                return $"{StructureAdapter.GetTableText(Selection.Tables.Items.Count)}. Choose a table to explore its neighbors, or open the entire database.";

            return _isAnalyzed
                ? "The diagram could not be shown."
                : "This database has not been analyzed yet. Select Analyze to read its structure.";
        }
    }

    /// <returns>The reason of the failure, or null when the database can be shown.</returns>
    public Task<string?> OpenAsync() => _isAnalyzed ? LoadAsync() : Task.FromResult<string?>(null);

    public Task AnalyzeAsync() => _analysis.AnalyzeAsync(_database);

    public void Dispose()
    {
        _isClosed = true;
        _analysis.Started -= ShowStart;
        _analysis.Completed -= RenewStructure;
        Selection.Perspectives.SelectionChanged -= FollowEditedTables;
        Selection.Dispose();
        _lastLoading++;
        Diagram.Dispose();
    }

    // The analysis may start from the list of the databases.
    private void ShowStart(IDatabase database)
    {
        if (database.Id == _database.Id)
            NotifyChange();
    }

    private async void RenewStructure(IDatabase database, string? analysisError)
    {
        if (database.Id != _database.Id)
            return;

        _isAnalyzed |= analysisError is null;
        NotifyChange();
        if (analysisError is null && await LoadAsync() is { } error)
            DiagramFailed?.Invoke($"Database \"{Name}\" was analyzed, but its new diagram could not be shown: {error}");
    }

    private async Task<string?> LoadAsync()
    {
        var loading = ++_lastLoading;
        var (structure, isLarge, options, columns, error) = await _diagrams.LoadAsync(_database);
        if (Selection.Structure is null)
            await Selection.Perspectives.LoadAsync();
        await LoadFavoritesAsync();

        // The page is closed or waits for a more recent structure.
        if (loading != _lastLoading)
            return null;
        if (structure is null)
            return error;

        // The user may have changed the options since the first loading.
        if (Selection.Structure is null)
        {
            Options.TakeDefault(options!, columns);
            await Options.LoadAsync();
            if (loading != _lastLoading)
                return null;
        }

        var lostSelection = Selection.GetLossText();
        Selection.Renew(structure, isLarge);
        if (Selection.Exploration is not null || Selection.Item is not null)
            lostSelection = null;
        if (!Selection.HasSelection)
        {
            Diagram.Clear(Selection.Item);
            if (lostSelection is not null)
                DiagramFailed?.Invoke($"{lostSelection} Choose another table.");
            return null;
        }

        error = await Diagram.ShowAsync(CreateRequest(), SelectionName, null, false);
        if (error is null && lostSelection is not null && Selection.Exploration is null)
            DiagramFailed?.Invoke($"{lostSelection} The entire database is shown.");
        return error;
    }

    private DiagramRequestViewModel CreateRequest() => new()
    {
        Structure = Selection.Structure!,
        Item = Selection.Item,
        Exploration = Selection.Exploration,
        Options = Options.Current!,
        ColumnDisplay = Options.ChosenColumnDisplay,
        Content = Selection.CreateContent(Options.ColumnDisplay.Display, _favorites)
    };

    private void FollowShownDiagram(DiagramRequestViewModel request)
    {
        RefreshMarks();
        ShowSelectedTables();
        Options.Save(request.Options, request.ColumnDisplay);
    }

    private void ReturnToShownDiagram(DiagramRequestViewModel request)
    {
        Options.Return(request);
        Selection.Return(Diagram.Item, Diagram.Exploration, Diagram.IsEntireDatabase);
    }

    // An empty name refreshes every property.
    private void NotifyChange()
    {
        Selection.Refresh();
        Options.Refresh();
        Diagram.Refresh();
        Panels.SetContent(Selection.HasStructure, Diagram.SqlSource is not null);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
    }
}
