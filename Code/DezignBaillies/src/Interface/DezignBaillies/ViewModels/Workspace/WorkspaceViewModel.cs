using System.ComponentModel;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Services;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>
/// The page of an opened database. It opens the database, follows its analyses, even one started from another page,
/// and links the parts of the page: what the user chose, the options, the diagram, the favorites and the documentation. These parts do not know the page.
/// </summary>
public sealed class WorkspaceViewModel : INotifyPropertyChanged, IDisposable
{
    private IDatabase _database;
    private AnalysisService _analysis;
    private DiagramService _diagrams;
    private TimeProvider _time;
    private bool _isAnalyzed;
    private int _lastLoading;
    private bool _isClosed;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gives the reason why a new diagram cannot be shown.</summary>
    public event Action<string>? DiagramFailed;

    /// <summary>The user starts to drag a table of the diagram.</summary>
    public event Action<TableItemViewModel>? TableDragged;

    public WorkspaceViewModel(IDatabase database, bool isAnalyzed, AnalysisService analysis, DiagramService diagrams,
        DiagramSelectionViewModel selection, DiagramOptionsViewModel options, DiagramViewModel diagram, FavoriteMarksViewModel favorites,
        ObjectContentViewModel content, DocumentationViewModel documentation, TimeProvider time)
    {
        _database = database;
        _isAnalyzed = isAnalyzed;
        _analysis = analysis;
        _diagrams = diagrams;
        _time = time;
        _analysis.Started += ShowStart;
        _analysis.Completed += RenewStructure;

        Selection = selection;
        Selection.Changed += NotifyChange;
        Selection.DiagramRequested += ShowDiagram;
        Selection.Failed += Fail;
        Selection.Perspectives.SelectionChanged += FollowEditedPerspective;

        Options = options;
        Options.Changed += NotifyChange;
        Options.DiagramRequested += () => ShowDiagram(null, false);
        Options.Failed += Fail;

        Diagram = diagram;
        Diagram.Changed += NotifyChange;
        Diagram.Shown += CompleteShownDiagram;
        Diagram.Failed += ReturnToShownDiagram;
        Diagram.TableClicked += ToggleTable;
        Diagram.TableDragged += DragTable;

        Favorites = favorites;
        Favorites.DiagramRequested += ShowMarkedTable;
        Favorites.Failed += Fail;
        Content = content;
        Documentation = documentation;
    }

    public int? DatabaseId => _database.Id;

    public string Name => _database.Name;

    /// <summary>When the structure on the screen was read, or what happens to it.</summary>
    public string AnalysisText => !CanGetStructure ? "Reading the structure..."
        : _database.LastAnalyzedAt is { } date ? DatabaseAdapter.GetAnalysisText(date, _time)
        : _isAnalyzed ? "" : "Structure not read yet";

    /// <summary>The tables, the views, the stored procedures, the functions and the perspectives, and what the user chose in them.</summary>
    public DiagramSelectionViewModel Selection { get; set; }

    /// <summary>How the diagram looks.</summary>
    public DiagramOptionsViewModel Options { get; set; }

    /// <summary>The diagram on the screen.</summary>
    public DiagramViewModel Diagram { get; set; }

    /// <summary>The favorite columns and their marks in the diagram.</summary>
    public FavoriteMarksViewModel Favorites { get; set; }

    /// <summary>The SQL text and the data of the object on the screen.</summary>
    public ObjectContentViewModel Content { get; set; }

    /// <summary>The documentation of the entire database, whatever the diagram shows.</summary>
    public DocumentationViewModel Documentation { get; set; }

    /// <summary>State of the panels around the diagram.</summary>
    public PanelsViewModel Panels { get; set; } = new();

    /// <summary>The SQL dialect of the database, or null.</summary>
    public ISqlSyntax? SqlSyntax { get; set; }

    public bool CanGetStructure => !_analysis.IsRunning(_database);

    /// <summary>Text shown in place of the diagram.</summary>
    public string Message
    {
        get
        {
            if (Diagram.Current is not null)
                return "";
            if (!CanGetStructure)
                return "The structure of the database is being read...";

            if (Selection.HasSelection)
                return "The diagram is being generated...";
            if (Diagram.SqlSource is { HasTables: false } source)
                return source.Notice!;
            if (Selection.HasStructure)
                return $"{StructureAdapter.GetTableText(Selection.Tables.Items.Count)}. Choose a table to explore its neighbors, or open the entire database.";

            return _isAnalyzed
                ? "The diagram could not be shown."
                : "The structure of this database has not been read yet. Select Structure to read it.";
        }
    }

    /// <summary>Text shown in place of the documentation.</summary>
    public string DocumentationMessage => Selection.HasStructure ? ""
        : !CanGetStructure ? "The structure of the database is being read..."
        : _isAnalyzed ? "The documentation could not be shown."
        : "The structure of this database has not been read yet. Select Structure to read it.";

    #region Database

    /// <returns>The reason of the failure, or null when the database can be shown.</returns>
    public Task<string?> OpenAsync() => _isAnalyzed ? LoadAsync() : Task.FromResult<string?>(null);

    public Task GetStructureAsync() => _analysis.GetStructureAsync(_database);

    /// <summary>Takes the name and the connection that the user has just changed. The next analysis uses them.</summary>
    public void TakeConnection(IDatabase edited)
    {
        _database.Name = edited.Name;
        _database.ConnectionSettings = edited.ConnectionSettings;
        Documentation.Take(null);
        NotifyChange();
    }

    /// <summary>
    /// Takes the perspectives, the favorites and the look that the database now uses. What the user explored stays, but an edited perspective is forgotten.
    /// </summary>
    public async Task RenewDisplayAsync()
    {
        if (Selection.Perspectives.IsEditing)
            Selection.Perspectives.Cancel();
        await Selection.Perspectives.LoadAsync();
        await Favorites.RenewAsync();

        // Without analysis, the look is read with the first structure.
        if (!Selection.HasStructure || _isClosed)
            return;

        await Options.LoadAsync();
        if (_isClosed)
            return;

        if (Selection.Item is PerspectiveItemViewModel)
            Selection.ShowOpening();
        else if (Selection.HasSelection)
            ShowDiagram("", true);
        NotifyChange();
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

        // The analysis may come from another list of the databases.
        if (analysisError is null)
            _database.LastAnalyzedAt = database.LastAnalyzedAt;
        NotifyChange();
        if (analysisError is null && await LoadAsync() is { } error)
            Fail($"The structure of database \"{Name}\" was read, but its new diagram could not be shown: {error}");
    }

    private async Task<string?> LoadAsync()
    {
        var loading = ++_lastLoading;
        var (structure, isLarge, options, columns, error) = await _diagrams.LoadAsync(_database);
        if (!Selection.HasStructure)
            await Selection.Perspectives.LoadAsync();
        await Favorites.LoadAsync();

        // The page is closed or waits for a more recent structure.
        if (loading != _lastLoading)
            return null;
        if (structure is null)
            return error;

        // The user may have changed the options since the first loading.
        if (!Selection.HasStructure)
        {
            Options.TakeDefault(options!, columns);
            await Options.LoadAsync();
            if (loading != _lastLoading)
                return null;
        }

        var lostSelection = Selection.GetLossText();
        Selection.Renew(structure, isLarge);
        Documentation.Take(structure);
        if (Selection.Exploration is not null || Selection.Item is not null)
            lostSelection = null;
        if (!Selection.HasSelection)
        {
            Diagram.Clear(Selection.Item);
            if (lostSelection is not null)
                Fail($"{lostSelection} Choose another table.");
            return null;
        }

        error = await Diagram.ShowAsync(CreateRequest(), SelectionName, null, false);
        if (error is null && lostSelection is not null && Selection.Exploration is null)
            Fail($"{lostSelection} The entire database is shown.");
        return error;
    }

    #endregion

    #region Diagram

    private string SelectionName => Selection.Item?.Name ?? Name;

    public void RefreshDiagramEngine()
    {
        if (Diagram.LastRequest is not null && Selection.HasSelection)
            ShowDiagram(null, false);
    }

    private DiagramRequestViewModel CreateRequest() => new()
    {
        Structure = Selection.Structure!,
        Item = Selection.Item,
        Exploration = Selection.Exploration,
        Options = Options.Current!,
        ColumnDisplay = Options.ChosenColumnDisplay,
        Content = Selection.CreateContent(Options.ColumnDisplay.Display, Favorites.Columns)
    };

    // Without anything to draw, only the chosen object stays, for its SQL text.
    private async void ShowDiagram(string? changedTableId, bool canKeepDiagram)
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

    private void CompleteShownDiagram(DiagramRequestViewModel request)
    {
        Favorites.RefreshMarks();
        OutlineEditedTables();
        Options.Save(request.Options, request.ColumnDisplay);
    }

    private void ReturnToShownDiagram(DiagramRequestViewModel request)
    {
        Options.Return(request);
        Selection.Return(Diagram.Item, Diagram.Exploration, Diagram.IsEntireDatabase);
    }

    private void ToggleTable(string tableId)
    {
        // The diagram on the screen may no longer match the choice of the user, for example after an analysis.
        if (Selection.Exploration is { } exploration && Diagram.Exploration?.StartTables.SequenceEqual(exploration.StartTables) == true)
            Selection.Toggle(tableId);
    }

    private void DragTable(string tableId)
    {
        if (HasPresentTables && Selection.Perspectives.IsEditing && Selection.Tables.Items.FirstOrDefault(item => item.Id == tableId) is { } table)
            TableDragged?.Invoke(table);
    }

    // The ids of an older structure may belong to other tables.
    private bool HasPresentTables => Diagram.ShownRequest?.Structure == Selection.Structure;

    // The columns of the diagram may depend on the mark.
    private void ShowMarkedTable(string tableId)
    {
        if (!_isClosed)
            ShowDiagram(tableId, true);
    }

    #endregion

    /// <summary>Shows the first rows of a table or of a view, with its diagram.</summary>
    public void ShowData(AddableItemViewModel item)
    {
        if (Content.ShowData(item))
            return;
        if (item is TableItemViewModel table)
            Selection.Show(table);
        else
            Selection.ShowTables((DependentItemViewModel)item);
    }

    #region Edited perspective

    private void FollowEditedPerspective()
    {
        Selection.FollowEditedTables();
        FollowMarkedTables();
        OutlineEditedTables();
    }

    // The tables that have the marks of the perspective change with the edition, even when the diagram contains the same tables.
    private void FollowMarkedTables()
    {
        if (!Selection.HasSelection || Diagram.LastRequest is not { } requested || requested.Structure != Selection.Structure)
            return;

        var request = CreateRequest();
        if (request.HasSameDrawing(requested) && request.HasSameMarkedColumns(requested))
            Favorites.RefreshMarks();
        else
            // The rows may become wider, so the last table of the list stays in place.
            ShowDiagram(Selection.Perspectives.Tables.LastOrDefault()?.Table?.Id ?? "", true);
    }

    private void OutlineEditedTables()
    {
        if (Diagram.Viewer is IExplorableViewer viewer && HasPresentTables)
            viewer.SelectedTables = Selection.Perspectives.IsEditing ? Selection.Perspectives.Tables.Select(item => item.Table?.Id).OfType<string>().ToList() : null;
    }

    #endregion

    private void Fail(string message) => DiagramFailed?.Invoke(message);

    // Each part shows values that depend on the other ones, so all of them are refreshed together. An empty name refreshes every property.
    private void NotifyChange()
    {
        Content.Take(Diagram.Item, Diagram.ShownRequest?.Structure);
        Panels.SetContent(Selection.HasStructure, Content.Item is not null);
        Selection.Refresh();
        Options.Refresh();
        Diagram.Refresh();
        Favorites.Refresh();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
    }

    public void Dispose()
    {
        _isClosed = true;
        _analysis.Started -= ShowStart;
        _analysis.Completed -= RenewStructure;
        Selection.Perspectives.SelectionChanged -= FollowEditedPerspective;
        Selection.Dispose();
        _lastLoading++;
        Diagram.Dispose();
        Content.Dispose();
    }
}
