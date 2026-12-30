using System.ComponentModel;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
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
    private int _lastRequest;
    private IDatabaseStructure? _structure;
    private IList<TableItemViewModel> _tables = [];
    private IDatabaseStructure? _shownStructure;
    private ListItemViewModel? _selectedItem;
    private ListItemViewModel? _shownItem;
    private bool _isEntireDatabase;
    private bool _isLarge;
    private IExploration? _exploration;
    private IExploration? _shownExploration;
    private IDisplayModelService _displayModels;
    private (IDiagramOptions Options, ColumnDisplayEnum Columns) _defaultDisplay;
    private (IDiagramOptions Options, ColumnDisplayViewModel Columns)? _savedDisplay;
    private Task _displaySaving = Task.CompletedTask;
    private IDiagramOptions? _options;
    private IDiagramOptions? _shownOptions;
    private ColumnDisplayViewModel _columnDisplay;
    private ColumnDisplayViewModel _shownColumnDisplay;
    private IDiagramContent? _shownContent;
    private IDiagramContent? _requestedContent;
    private IDatabaseStructure? _requestedStructure;
    private ISet<(string SchemaName, string TableName, string ColumnName)>? _favorites;
    private HashSet<(IPerspective? Perspective, (string SchemaName, string TableName, string ColumnName) Column)> _savingMarks = [];
    private bool _isClosed;
    private string _search = "";
    private IDictionary<ITable, IList<ITableUser>> _users = new Dictionary<ITable, IList<ITableUser>>();

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gives the reason why a new diagram cannot be shown.</summary>
    public event Action<string>? DiagramFailed;

    /// <summary>The user starts to drag a table of the diagram.</summary>
    public event Action<TableItemViewModel>? TableDragged;

    public WorkspaceViewModel(IDatabase database, bool isAnalyzed, AnalysisService analysis, DiagramService diagrams, IPerspectiveService perspectives,
        IDisplayModelService displayModels)
    {
        _database = database;
        _isAnalyzed = isAnalyzed;
        _analysis = analysis;
        _diagrams = diagrams;
        Views = new DependentListViewModel("view", schema => schema.Views, diagrams.Exploration);
        StoredProcedures = new DependentListViewModel("procedure", schema => schema.StoredProcedures, diagrams.Exploration);
        Functions = new DependentListViewModel("function", schema => schema.Functions, diagrams.Exploration);
        _displayModels = displayModels;
        Perspectives = new PerspectivesViewModel(database, perspectives, displayModels);
        Perspectives.Opened += Show;
        Perspectives.Deleted += Leave;
        Perspectives.SelectionChanged += FollowEditedTables;
        _analysis.Started += ShowStart;
        _analysis.Completed += RenewStructure;
        _shownColumnDisplay = _columnDisplay = AvailableColumnDisplays[0];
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
    public string Title => HasStructure ? $"{Name} ({_tables.Count})" : Name;

    public DependentListViewModel Views { get; set; }

    public DependentListViewModel StoredProcedures { get; set; }

    public DependentListViewModel Functions { get; set; }

    public PerspectivesViewModel Perspectives { get; set; }

    /// <summary>The SQL dialect of the database, or null.</summary>
    public ISqlSyntax? SqlSyntax { get; set; }

    /// <summary>State of the panels around the diagram.</summary>
    public PanelsViewModel Panels { get; set; } = new();

    /// <summary>The diagram shown at this moment, or null.</summary>
    public IDatabaseDiagram? Diagram { get; set; }

    /// <summary>Name of the diagram shown at this moment.</summary>
    public string DiagramName => _shownItem switch
    {
        TableItemViewModel item => $"{Name} - {item.Table.Name}",
        DependentItemViewModel item => $"{Name} - {item.Source.Name}",
        { } item => $"{Name} - {item.Name}",
        null => Name
    };

    public object? Viewer => Diagram?.Viewer;

    public bool CanSave => Diagram is not null;

    public bool CanAnalyze => !_analysis.IsRunning(_database);

    /// <summary>Number of tables in the diagram shown at this moment, and of the tables that a perspective lost.</summary>
    public string TableCount
    {
        get
        {
            if (Diagram is null)
                return "";

            var count = _shownContent!.Structure.Schemas.Sum(schema => schema.Tables.Count);
            var missing = _shownItem is PerspectiveItemViewModel item
                ? item.Perspective.Tables.Count - Perspectives.FindTables(_shownStructure!, item).Count
                : 0;
            return missing > 0 ? $"{GetCountText(count)}, {missing} missing" : GetCountText(count);
        }
    }

    /// <summary>Whether tables, a view, a stored procedure, a perspective or the entire database are chosen. The options of the diagram wait for this choice.</summary>
    public bool HasSelection => _isEntireDatabase || _exploration is not null;

    private string SelectionName => _selectedItem?.Name ?? Name;

    #region SQL text

    /// <summary>The view, the stored procedure or the function shown at this moment, or null.</summary>
    public DependentItemViewModel? SqlSource => _shownItem as DependentItemViewModel;

    #endregion

    #region Options

    public IList<DiagramLayoutEnum> AvailableLayouts { get; set; } = Enum.GetValues<DiagramLayoutEnum>();

    public DiagramLayoutEnum Layout
    {
        get => _options?.Layout ?? AvailableLayouts[0];
        set => ChangeOptions(value, ShowTypes, Marks);
    }

    /// <summary>The present layout, and what a switch does.</summary>
    public string LayoutText => $"{Layout} layout. Switch to {NextLayout.ToString().ToLowerInvariant()}.";

    private DiagramLayoutEnum NextLayout => AvailableLayouts[(AvailableLayouts.IndexOf(Layout) + 1) % AvailableLayouts.Count];

    public void SwitchLayout() => Layout = NextLayout;

    /// <summary>Whether the tables show the type of their columns.</summary>
    public bool ShowTypes
    {
        get => _options?.ShowTypes ?? true;
        set => ChangeOptions(Layout, value, Marks);
    }

    /// <summary>The types have no place without the columns, but the choice stays for their return.</summary>
    public bool CanShowTypes => HasSelection && ColumnDisplay.Display != ColumnDisplayEnum.None;

    /// <summary>Whether the user sees and changes their favorite columns in the diagram.</summary>
    public bool ShowFavorites
    {
        get => Marks.Contains(ColumnMarkEnum.Favorite);
        set => ShowMark(ColumnMarkEnum.Favorite, value);
    }

    /// <summary>Whether the user sees and changes the favorite columns of the perspective in the diagram.</summary>
    public bool ShowPerspectiveFavorites
    {
        get => Marks.Contains(ColumnMarkEnum.PerspectiveFavorite);
        set => ShowMark(ColumnMarkEnum.PerspectiveFavorite, value);
    }

    // The kinds of marks chosen by the user, always in the same order.
    private IList<ColumnMarkEnum> Marks => _options?.Marks ?? Enum.GetValues<ColumnMarkEnum>();

    private void ShowMark(ColumnMarkEnum mark, bool isShown) =>
        ChangeOptions(Layout, ShowTypes, Enum.GetValues<ColumnMarkEnum>().Where(item => item == mark ? isShown : Marks.Contains(item)).ToList());

    /// <summary>The favorites are chosen where they matter, if the viewer can show them. The choice of the option stays.</summary>
    public bool CanShowFavorites => CanMark && _favorites is not null;

    /// <summary>The favorites of a perspective need a perspective, shown or being edited. The choice of the option stays.</summary>
    public bool CanShowPerspectiveFavorites => CanMark && HasPerspective;

    public IList<ColumnDisplayViewModel> AvailableColumnDisplays { get; set; } =
    [
        new() { Display = ColumnDisplayEnum.All, Name = "All fields", IconName = "ic_fluent_text_bullet_list_square_20_regular" },
        new() { Display = ColumnDisplayEnum.Keys, Name = "Keys only", IconName = "ic_fluent_key_20_regular" },
        new() { Display = ColumnDisplayEnum.KeysAndFavorites, Name = "Keys and favorites", IconName = "ic_fluent_star_line_horizontal_3_20_regular" },
        new() { Display = ColumnDisplayEnum.KeysAndAllFavorites, Name = "Keys and all favorites", IconName = "ic_fluent_bookmark_multiple_20_regular" },
        new() { Display = ColumnDisplayEnum.KeysAndUsedColumns, Name = "Keys and used fields", IconName = "ic_fluent_code_20_regular" },
        new() { Display = ColumnDisplayEnum.None, Name = "No fields", IconName = "ic_fluent_slide_text_title_20_regular" }
    ];

    /// <summary>
    /// The columns that the tables show. Without perspective, its favorites are not shown, but this choice returns with the next perspective.
    /// In the same way, the used columns need a view, a stored procedure or a function.
    /// </summary>
    public ColumnDisplayViewModel ColumnDisplay
    {
        get => _columnDisplay.Display switch
        {
            ColumnDisplayEnum.KeysAndAllFavorites when !HasPerspective => Find(ColumnDisplayEnum.KeysAndFavorites),
            ColumnDisplayEnum.KeysAndUsedColumns when !HasSource => Find(ColumnDisplayEnum.Keys),
            _ => _columnDisplay
        };
        set
        {
            if (!HasSelection || !value.IsAvailable)
                return;

            var previous = ColumnDisplay;
            _columnDisplay = value;
            NotifyChange();
            if (value != previous)
                ShowSelection();
            else
                SaveDisplay(_options!, value);
        }
    }

    private ColumnDisplayViewModel Find(ColumnDisplayEnum display) => AvailableColumnDisplays.First(item => item.Display == display);

    // Whether the diagram comes from a view, a stored procedure or a function.
    private bool HasSource => _selectedItem is DependentItemViewModel { HasTables: true };

    /// <summary>Why some tables show more than the used fields, or an empty text.</summary>
    public string FieldsNotice
    {
        get
        {
            if (Diagram is null || _shownColumnDisplay.Display != ColumnDisplayEnum.KeysAndUsedColumns || _shownItem is not DependentItemViewModel item)
                return "";

            var columns = _diagrams.Exploration.FindUsedColumns(item.Source);
            if (GetTables(item).Any(table => !columns.ContainsKey(table)))
                return "The used fields are not known yet, so all the fields are shown. Select Analyze to read them.";

            return columns.Values.Count(list => list is null) switch
            {
                0 => "",
                1 => "1 table shows all its fields, because the used ones are not all known.",
                var count => $"{count} tables show all their fields, because the used ones are not all known."
            };
        }
    }

    /// <summary>The present choice, and what the button does.</summary>
    public string ColumnDisplayText => $"{ColumnDisplay.Name}. Choose the fields to show.";

    private void ChangeOptions(DiagramLayoutEnum layout, bool showTypes, IList<ColumnMarkEnum> marks)
    {
        if (!HasSelection || (layout == Layout && showTypes == ShowTypes && marks.SequenceEqual(Marks)))
            return;

        _options = _diagrams.CreateOptions(layout, showTypes, marks);
        ShowSelection();
    }

    // Without saved settings, the database follows the ones of the application until the user changes something.
    private async Task LoadDisplayAsync()
    {
        IDisplaySettings? settings = null;
        try
        {
            settings = await _displayModels.GetSettingsAsync(_database);
        }
        catch (Exception error)
        {
            DiagramFailed?.Invoke($"The display settings could not be read: {error.Message}");
        }

        _options = settings is null ? _defaultDisplay.Options : _diagrams.CreateOptions(settings.Layout, settings.ShowTypes, settings.Marks);
        _columnDisplay = Find(settings?.ColumnDisplay ?? _defaultDisplay.Columns);
        _savedDisplay = (_options, _columnDisplay);
    }

    // Called when the diagram is shown, so a choice that cannot be drawn never returns at the next opening.
    private void SaveDisplay(IDiagramOptions options, ColumnDisplayViewModel columns)
    {
        if (_savedDisplay == (options, columns))
            return;

        _savedDisplay = (options, columns);
        _displaySaving = SaveDisplayAsync(_displaySaving, options, columns.Display);
    }

    // The choices are saved one after the other.
    private async Task SaveDisplayAsync(Task previous, IDiagramOptions options, ColumnDisplayEnum columns)
    {
        await previous;
        try
        {
            await _displayModels.SaveSettingsAsync(_database, options, columns);
        }
        catch (Exception error)
        {
            DiagramFailed?.Invoke($"The display settings could not be saved: {error.Message}");
        }
    }

    /// <summary>
    /// Takes the perspectives, the favorites and the look that the database now uses. What the user explored stays, but an edited perspective is forgotten.
    /// </summary>
    public async Task RenewDisplayAsync()
    {
        if (Perspectives.IsEditing)
            Perspectives.Cancel();
        await Perspectives.LoadAsync();
        _favorites = null;
        await LoadFavoritesAsync();

        // Without analysis, the look is read with the first structure.
        if (_structure is null || _isClosed)
            return;

        await LoadDisplayAsync();
        if (_isClosed)
            return;

        if (_selectedItem is PerspectiveItemViewModel)
            ShowOpening(!_isLarge);
        else if (HasSelection)
            ShowSelection("", true);
        NotifyChange();
    }

    #endregion

    #region Marks

    private bool HasPerspective => Perspectives.IsEditing || _selectedItem is PerspectiveItemViewModel;

    // The marks need rows that depend on the choices of the user, and a viewer that can show them.
    private bool CanMark => HasSelection && Viewer is null or IMarkableViewer
        && ColumnDisplay.Display is not (ColumnDisplayEnum.Keys or ColumnDisplayEnum.None);

    // The perspective being edited, otherwise the chosen one.
    private (IList<(string SchemaName, string TableName)> Tables, ISet<(string SchemaName, string TableName, string ColumnName)> FavoriteColumns)? GetPerspective(ListItemViewModel? item) =>
        Perspectives.IsEditing ? (Perspectives.GetTableNames(), Perspectives.FavoriteColumns)
        : item is PerspectiveItemViewModel { Perspective: var perspective } ? (perspective.Tables, perspective.FavoriteColumns)
        : null;

    // The columns that have a mark, in the diagram shown at this moment.
    private ISet<(string SchemaName, string TableName, string ColumnName)>? GetMarkedColumns(ColumnMarkEnum mark) =>
        mark == ColumnMarkEnum.Favorite ? _favorites : GetPerspective(_shownItem)?.FavoriteColumns;

    // The mark changes at once. It comes back when the change cannot be saved.
    private async void ToggleMark(ColumnMarkEnum mark, string columnId)
    {
        if (!GetColumnNames(_shownContent!).TryGetValue(columnId, out var column) || GetMarkedColumns(mark) is not { } markedColumns)
            return;

        // The perspective may have changed since the diagram on the screen was requested.
        var isOfPerspective = mark == ColumnMarkEnum.PerspectiveFavorite;
        if (isOfPerspective && !GetPerspective(_shownItem)!.Value.Tables.Contains((column.SchemaName, column.TableName)))
            return;

        // The favorites of the perspective being edited are saved with it.
        var isMarked = !markedColumns.Contains(column);
        if (isOfPerspective && Perspectives.IsEditing)
        {
            Perspectives.MarkFavorite(column, isMarked);
            RefreshMarks();
        }
        else if (!await SaveMarkAsync(isOfPerspective ? ((PerspectiveItemViewModel)_shownItem!).Perspective : null, column, isMarked, markedColumns))
            return;

        // The shown columns may depend on this mark. Otherwise, the diagram stays.
        if (!_isClosed && HasSelection && ColumnDisplay.Display != ColumnDisplayEnum.All)
            ShowSelection(_tables.FirstOrDefault(item => (item.Table.SchemaName, item.Table.Name) == (column.SchemaName, column.TableName))?.Id ?? "", true);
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
            : await Perspectives.SaveFavoriteAsync(perspective, column, isMarked);
        _savingMarks.Remove((perspective, column));
        if (error is not null)
        {
            Mark(!isMarked);
            DiagramFailed?.Invoke($"The favorites{(perspective is null ? "" : $" of the perspective \"{perspective.Name}\"")} could not be saved: {error}");
        }

        return true;
    }

    private static Dictionary<string, (string SchemaName, string TableName, string ColumnName)> GetColumnNames(IDiagramContent content) =>
        content.TableIds.Keys.SelectMany(table => table.Columns, (table, column) => (Id: content.ColumnIds[column], Name: (table.SchemaName, table.Name, column.Name)))
            .ToDictionary(item => item.Id, item => item.Name);

    // A favorite may have changed since the content was prepared.
    private void RefreshMarks()
    {
        if (_shownContent is null || Diagram is null)
            return;

        var names = GetColumnNames(_shownContent);
        foreach (var (mark, columns) in _shownContent.ColumnMarks)
        {
            if (GetMarkedColumns(mark) is not { } markedColumns)
                continue;

            foreach (var id in columns.Keys.ToList())
                columns[id] = markedColumns.Contains(names[id]);
        }

        if (Viewer is IMarkableViewer viewer)
            viewer.ColumnMarks = GetShownMarks(_shownContent, _shownOptions!).ToDictionary(mark => mark, mark => _shownContent.ColumnMarks[mark]);
    }

    private static IList<ColumnMarkEnum> GetShownMarks(IDiagramContent content, IDiagramOptions options) =>
        options.Marks.Where(content.ColumnMarks.ContainsKey).ToList();

    // Whether two contents give the same drawing, except the marks inside the space reserved for them.
    private static bool HasSameDrawing(IDiagramContent content, IDiagramContent other, IDiagramOptions options) =>
        content.TableIds.Values.ToHashSet().SetEquals(other.TableIds.Values)
        && GetShownMarks(content, options).SequenceEqual(GetShownMarks(other, options))
        && GetColumnNames(content).Keys.ToHashSet().SetEquals(GetColumnNames(other).Keys);

    // The tables that have the marks of the perspective change with the edition, even when the diagram contains the same tables.
    private void FollowMarkedTables()
    {
        if (!HasSelection || _requestedContent is null || _requestedStructure != _structure)
            return;

        var content = CreateContent();
        if (HasSameDrawing(content, _requestedContent, _options!)
            && content.ColumnMarks.All(mark => _requestedContent.ColumnMarks.TryGetValue(mark.Key, out var columns) && mark.Value.Keys.ToHashSet().SetEquals(columns.Keys))
            && content.ColumnMarks.Count == _requestedContent.ColumnMarks.Count)
            RefreshMarks();
        else
            // The rows may become wider, so the last table of the list stays in place.
            ShowSelection(Perspectives.Tables.LastOrDefault()?.Table?.Id ?? "", true);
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

    #region Tables

    public bool HasStructure => _structure is not null;

    public string Search
    {
        get => _search;
        set
        {
            _search = value;
            ShowMatchingTables();
        }
    }

    public IList<TableItemViewModel> MatchingTables { get; set; } = [];

    public bool HasNoMatch => _tables.Count > 0 && MatchingTables.Count == 0;

    public bool IsEntireDatabase => _isEntireDatabase;

    /// <summary>
    /// Shows a table and its neighbors, or the entire database when the table is null.
    /// The tables of the perspective being edited stay visible.
    /// </summary>
    public void Show(TableItemViewModel? table)
    {
        _exploration = table is null ? null : Explore(_diagrams.Exploration.Start(table.Table));
        Select(table, table is null);
        ShowSelection();
    }

    /// <summary>
    /// Shows the tables that a view, a stored procedure or a function uses and the links between them, without their neighbors.
    /// Without table, only its SQL text is shown.
    /// </summary>
    public void ShowTables(DependentItemViewModel item)
    {
        if (!item.HasTables && GetEditedTables().Count == 0)
        {
            _exploration = null;
            Select(item, false);
            ClearDiagram(item);
            _diagrams.ShowStatus($"\"{item.Name}\" has no diagram.");
            return;
        }

        _exploration = Explore(_diagrams.Exploration.Start(GetTables(item)));
        Select(item, false);
        ShowSelection();
    }

    private static IList<ITable> GetTables(DependentItemViewModel? item) => item?.Tables?.Select(table => table.Table).ToList() ?? [];

    // Finds the same view, procedure or function in the last analysis.
    private DependentItemViewModel? Find(DependentItemViewModel item) => item.Source switch
    {
        IView => Views.Find(item),
        IFunction => Functions.Find(item),
        _ => StoredProcedures.Find(item)
    };

    private void Show(PerspectiveItemViewModel perspective)
    {
        var tables = Perspectives.FindTables(_structure!, perspective);
        if (tables.Count == 0)
        {
            DiagramFailed?.Invoke($"No table of the perspective \"{perspective.Name}\" exists in this database.");
            return;
        }

        // Only the tables of the perspective are shown, without their neighbors.
        // While it is edited, its list replaces its saved tables.
        _exploration = Explore(_diagrams.Exploration.Start(perspective == Perspectives.Edited ? [] : tables));
        Select(perspective, false);
        ShowSelection();
    }

    // The tables of the perspective being edited are added to each exploration.
    private IExploration Explore(IExploration exploration)
    {
        exploration.KeptTables = GetEditedTables();
        return exploration;
    }

    private IList<ITable> GetEditedTables() => Perspectives.IsEditing
        ? Perspectives.Tables.Select(item => item.Table?.Table).OfType<ITable>().ToList()
        : [];

    // The diagram always contains the tables of the perspective being edited, in addition to the explored ones.
    private void FollowEditedTables()
    {
        // The entire database already contains them.
        if (_structure is not null && !_isEntireDatabase)
            KeepEditedTables(_structure);
        FollowMarkedTables();
        Views.FollowTables();
        StoredProcedures.FollowTables();
        Functions.FollowTables();
        ShowSelectedTables();
    }

    private void KeepEditedTables(IDatabaseStructure structure)
    {
        var exploration = _exploration ?? Explore(_diagrams.Exploration.Start([]));
        var previous = _exploration?.KeptTables ?? [];
        var tables = GetEditedTables();
        var start = _selectedItem is not null && _selectedItem == Perspectives.Edited ? [] : exploration.StartTables;
        if (previous.SequenceEqual(tables) && start.Count == exploration.StartTables.Count)
            return;

        _exploration = _diagrams.Exploration.ChangeTables(structure, exploration, start, tables);
        if (_exploration is null)
        {
            // An empty list does not open the entire database while the user composes it.
            ShowOpening(!_isLarge && !Perspectives.IsEditing);
            return;
        }

        NotifyChange();
        var changed = tables.Except(previous).LastOrDefault() ?? previous.Except(tables).LastOrDefault();
        ShowSelection(_tables.FirstOrDefault(item => item.Table == changed)?.Id ?? "", true);
    }

    private void ShowOpening(bool isEntireDatabase)
    {
        _exploration = null;
        SelectExploration(null, isEntireDatabase);
        if (HasSelection)
            ShowSelection();
        else
            ClearDiagram();
    }

    // Without its perspective, the page returns to the state of its opening.
    private void Leave(PerspectiveItemViewModel perspective)
    {
        _diagrams.ShowStatus($"Perspective \"{perspective.Name}\" deleted.");
        if (perspective == _selectedItem)
            ShowOpening(!_isLarge);
    }

    // A table of the diagram adds its neighbors, or removes the ones it added.
    private void ToggleTable(string tableId)
    {
        // The diagram on the screen no longer matches the choice of the user, for example after an analysis.
        if (_exploration is null || _shownExploration?.StartTables.SequenceEqual(_exploration.StartTables) != true
            || _diagrams.Exploration.Toggle(_structure!, _exploration, tableId) is not { } exploration)
            return;

        _exploration = exploration;
        ShowSelection(tableId);
    }

    private void DragTable(string tableId)
    {
        // The ids of an older structure may belong to other tables.
        if (_shownStructure == _structure && Perspectives.IsEditing && _tables.FirstOrDefault(item => item.Id == tableId) is { } table)
            TableDragged?.Invoke(table);
    }

    // The diagram outlines the tables of the perspective being edited.
    private void ShowSelectedTables()
    {
        if (Viewer is IExplorableViewer viewer && _shownStructure == _structure)
            viewer.SelectedTables = Perspectives.IsEditing ? Perspectives.Tables.Select(item => item.Table?.Id).OfType<string>().ToList() : null;
    }

    private async void ShowSelection(string? changedTableId = null, bool canKeepDiagram = false)
    {
        var name = SelectionName;
        if (await LoadDiagramAsync(changedTableId, canKeepDiagram) is { } error)
            DiagramFailed?.Invoke($"The diagram for \"{name}\" could not be shown: {error}");
    }

    private void Select(ListItemViewModel? item, bool isEntireDatabase)
    {
        _isEntireDatabase = isEntireDatabase;
        _selectedItem?.IsSelected = false;
        _selectedItem = item;
        _selectedItem?.IsSelected = true;
        NotifyChange();
    }

    private void ShowTables(IDatabaseStructure structure, bool isLarge)
    {
        _structure = structure;
        _isLarge = isLarge;
        var ids = _diagrams.Exploration.GetTableIds(structure);
        _users = _diagrams.Exploration.FindUsers(structure);
        var hasSeveralSchemas = structure.Schemas.Count(schema => schema.Tables.Count > 0) > 1;
        _tables = structure.Schemas.SelectMany(schema => schema.Tables)
            .Select(table => new TableItemViewModel
            {
                Table = table,
                Id = ids[table],
                UserCount = _users.TryGetValue(table, out var users) ? users.Count : 0,
                Name = hasSeveralSchemas ? $"{table.SchemaName}.{table.Name}" : table.Name
            })
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        Views.Renew(structure, _tables);
        StoredProcedures.Renew(structure, _tables);
        Functions.Renew(structure, _tables);

        // The list of a table that nothing uses any more is closed.
        TableUsers = TableUsers is null ? null : CreateTableUsers(Find(TableUsers.Table));

        // A table of the perspective may exist again, and a view or a procedure may use other tables.
        if (_exploration is not null && _selectedItem is PerspectiveItemViewModel perspective && perspective != Perspectives.Edited)
            _exploration.StartTables = Perspectives.FindTables(structure, perspective);
        else if (_exploration is not null && _selectedItem is DependentItemViewModel item)
            _exploration.StartTables = GetTables(Find(item));
        else if (_selectedItem is DependentItemViewModel previous && Find(previous) is { HasTables: true } found)
            _exploration = Explore(_diagrams.Exploration.Start(GetTables(found)));

        // A small database is shown entirely when nothing is chosen, or when the chosen tables no longer exist.
        _exploration = _exploration is null ? null : _diagrams.Exploration.Renew(structure, _exploration);
        SelectExploration(_selectedItem, _isEntireDatabase || !isLarge);
        Perspectives.RenewTables(_tables);
        ShowMatchingTables();
    }

    // Without exploration, nothing or the entire database is selected.
    // After an analysis, the previous table, view or procedure is replaced by the new one.
    private void SelectExploration(ListItemViewModel? item, bool isEntireDatabase)
    {
        if (_exploration is null)
        {
            // An object without table has only its SQL text.
            var source = item is DependentItemViewModel { HasTables: false } previous ? Find(previous) : null;
            Select(source, source is null && isEntireDatabase);
        }
        else
            Select(item switch
            {
                PerspectiveItemViewModel => item,
                DependentItemViewModel source => Find(source),
                _ => _tables.FirstOrDefault(table => table.Table == _exploration.StartTables.FirstOrDefault())
            }, false);
    }

    private void ShowMatchingTables()
    {
        var search = Search.Trim();
        MatchingTables = _tables.Where(item => item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)).ToList();
        NotifyChange();
    }

    #endregion

    #region Table users

    /// <summary>What uses the table chosen by the user, shown in place of the tables, or null.</summary>
    public TableUsersViewModel? TableUsers { get; set; }

    /// <summary>Tells that the lists of users are perhaps incomplete, or null.</summary>
    public string? UsersNotice => GetDependentLists().Sum(list => list.Items.Count(item => item.Tables is null)) switch
    {
        0 => null,
        1 => "The tables used by 1 object are not known, so some uses may be missing.",
        var count => $"The tables used by {count} objects are not known, so some uses may be missing."
    };

    /// <summary>Lists what uses a table. The diagram does not change.</summary>
    public void ShowUsers(TableItemViewModel table)
    {
        TableUsers = CreateTableUsers(table);
        NotifyChange();
    }

    /// <summary>Goes back to the tables.</summary>
    public void HideUsers()
    {
        TableUsers = null;
        NotifyChange();
    }

    private IList<DependentListViewModel> GetDependentLists() => [Views, StoredProcedures, Functions];

    // Finds the same table, by schema and name, in the last analysis.
    private TableItemViewModel? Find(TableItemViewModel item) =>
        _tables.FirstOrDefault(other => other.Table.SchemaName == item.Table.SchemaName && other.Table.Name == item.Table.Name);

    private TableUsersViewModel? CreateTableUsers(TableItemViewModel? table)
    {
        if (table is null || !_users.TryGetValue(table.Table, out var tableUsers))
            return null;

        var users = tableUsers.ToDictionary(user => user.Source, user => user.Through);
        var names = GetDependentLists().SelectMany(list => list.Items).ToDictionary(item => item.Source, item => item.Name);
        var rows = new List<object>();
        foreach (var list in GetDependentLists())
        {
            var items = list.Items.Where(item => users.ContainsKey(item.Source))
                .Select(item => new TableUserViewModel { Item = item, Through = users[item.Source] is { } through ? names[through] : null })
                .ToList();
            if (items.Count > 0)
                rows.AddRange([list.Title, .. items]);
        }

        return new TableUsersViewModel { Table = table, Rows = rows };
    }

    #endregion

    /// <summary>Text shown in place of the diagram.</summary>
    public string Message
    {
        get
        {
            if (Diagram is not null)
                return "";
            if (!CanAnalyze)
                return "The database is being analyzed...";

            if (HasSelection)
                return "The diagram is being generated...";
            if (SqlSource is { HasTables: false } source)
                return source.Notice!;
            if (_structure is not null)
                return $"{GetCountText(_tables.Count)}. Choose a table to explore its neighbors, or open the entire database.";

            return _isAnalyzed
                ? "The diagram could not be shown."
                : "This database has not been analyzed yet. Select Analyze to read its structure.";
        }
    }

    /// <returns>The reason of the failure, or null when the database can be shown.</returns>
    public Task<string?> OpenAsync() => _isAnalyzed ? LoadAsync() : Task.FromResult<string?>(null);

    public Task AnalyzeAsync() => _analysis.AnalyzeAsync(_database);

    /// <returns>The reason of the failure, or null when the file is written.</returns>
    public Task<string?> SaveAsync(IDatabaseDiagram diagram, string path) => _diagrams.SaveAsync(diagram, path);

    public void Dispose()
    {
        _isClosed = true;
        _analysis.Started -= ShowStart;
        _analysis.Completed -= RenewStructure;
        Perspectives.Opened -= Show;
        Perspectives.Deleted -= Leave;
        Perspectives.SelectionChanged -= FollowEditedTables;
        _lastLoading++;
        _lastRequest++;
        ReplaceDiagram(null);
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
        if (_structure is null)
            await Perspectives.LoadAsync();
        await LoadFavoritesAsync();

        // The page is closed or waits for a more recent structure.
        if (loading != _lastLoading)
            return null;
        if (structure is null)
            return error;

        // The user may have changed the options since the first loading.
        if (_structure is null)
        {
            _defaultDisplay = (options!, columns);
            await LoadDisplayAsync();
            if (loading != _lastLoading)
                return null;
        }

        var lostSelection = GetLostSelectionText();
        ShowTables(structure, isLarge);
        if (_exploration is not null || _selectedItem is not null)
            lostSelection = null;
        if (!HasSelection)
        {
            ClearDiagram(_selectedItem);
            if (lostSelection is not null)
                DiagramFailed?.Invoke($"{lostSelection} Choose another table.");
            return null;
        }

        error = await LoadDiagramAsync();
        if (error is null && lostSelection is not null && _exploration is null)
            DiagramFailed?.Invoke($"{lostSelection} The entire database is shown.");
        return error;
    }

    private string? GetLostSelectionText() => _selectedItem switch
    {
        null => null,
        PerspectiveItemViewModel => $"No table of the perspective \"{_selectedItem.Name}\" exists any more.",
        DependentItemViewModel item => $"The {item.Kind} \"{item.Name}\" no longer exists, or its tables are not known.",
        _ => $"Table \"{_selectedItem.Name}\" no longer exists."
    };

    private IDiagramContent CreateContent() =>
        _diagrams.Exploration.GetContent(_structure!, _exploration, ColumnDisplay.Display, _favorites, GetPerspective(_selectedItem),
            (_selectedItem as DependentItemViewModel)?.Source);

    // The previous diagram stays until the new one is ready.
    private async Task<string?> LoadDiagramAsync(string? changedTableId = null, bool canKeepDiagram = false)
    {
        var request = ++_lastRequest;
        var name = SelectionName;
        var structure = _structure!;
        var exploration = _exploration;
        var item = _selectedItem;
        var options = _options!;
        var columnDisplay = _columnDisplay;
        var content = CreateContent();
        (_requestedContent, _requestedStructure) = (content, structure);
        if (canKeepDiagram && Diagram is not null && structure == _shownStructure && options == _shownOptions
            && HasSameDrawing(content, _shownContent!, options))
        {
            // The same tables are already on the screen, so nothing moves.
            _shownExploration = exploration;
            _shownItem = item;
            _shownColumnDisplay = columnDisplay;
            _shownContent = content;
            RefreshMarks();
            NotifyChange();
            SaveDisplay(options, columnDisplay);
            return null;
        }

        var (diagram, error) = await _diagrams.GenerateAsync(name, content, options);

        // After a click or a change of the edited perspective, the same viewer continues, so the user keeps their bearings.
        var continuedViewer = changedTableId is null ? null : Viewer as IExplorableViewer;
        if (diagram is not null && continuedViewer is null && request == _lastRequest)
            error = await _diagrams.CreateViewerAsync(name, diagram);
        if (request != _lastRequest)
        {
            // The page is closed or waits for a more recent diagram.
            (diagram?.Viewer as IDisposable)?.Dispose();
            return null;
        }

        if (diagram is null || error is not null)
        {
            _options = _shownOptions ?? options;
            _columnDisplay = _shownOptions is null ? columnDisplay : _shownColumnDisplay;
            (_requestedContent, _requestedStructure) = (_shownContent, _shownStructure);
            _exploration = _shownExploration is null ? null : _diagrams.Exploration.Renew(_structure!, _shownExploration);
            SelectExploration(_shownItem, Diagram is not null && _shownExploration is null);
            return error;
        }

        _shownStructure = structure;
        _shownExploration = exploration;
        _shownItem = item;
        _shownOptions = options;
        _shownColumnDisplay = columnDisplay;
        _shownContent = content;
        ShowDiagram(diagram, content.ExplorableTables, continuedViewer, changedTableId);
        SaveDisplay(options, columnDisplay);
        return null;
    }

    private void ShowDiagram(IDatabaseDiagram diagram, IList<string> explorableTables, IExplorableViewer? continuedViewer, string? changedTableId)
    {
        if (continuedViewer is not null)
        {
            continuedViewer.ClickableTables = explorableTables;
            continuedViewer.Show(diagram.Text, changedTableId!);
            diagram.Viewer = continuedViewer;
        }
        else if (diagram.Viewer is IExplorableViewer viewer)
        {
            viewer.ClickableTables = explorableTables;
            viewer.TableClicked += ToggleTable;
            viewer.TableDragged += DragTable;
        }

        if (continuedViewer is null && diagram.Viewer is IMarkableViewer markableViewer)
            markableViewer.MarkClicked += ToggleMark;

        ReplaceDiagram(diagram);
        RefreshMarks();
        ShowSelectedTables();
    }

    private void ClearDiagram(ListItemViewModel? item = null)
    {
        // A diagram still being generated is ignored.
        _lastRequest++;
        _shownExploration = null;
        _shownItem = item;
        _requestedContent = null;
        ReplaceDiagram(null);
    }

    private void ReplaceDiagram(IDatabaseDiagram? diagram)
    {
        var previous = Viewer;
        Diagram = diagram;
        NotifyChange();
        if (previous != Viewer)
            (previous as IDisposable)?.Dispose();
    }

    private static string GetCountText(int count) => count == 1 ? "1 table" : $"{count} tables";

    // An empty name refreshes every property.
    private void NotifyChange()
    {
        Panels.SetContent(HasStructure, SqlSource is not null);
        foreach (var item in AvailableColumnDisplays)
        {
            item.IsSelected = item == ColumnDisplay;
            item.IsAvailable = item.Display switch
            {
                ColumnDisplayEnum.KeysAndAllFavorites => HasPerspective,
                ColumnDisplayEnum.KeysAndUsedColumns => HasSource,
                _ => true
            };
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
    }
}
