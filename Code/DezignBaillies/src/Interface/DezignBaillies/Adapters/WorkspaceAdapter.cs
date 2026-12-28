using System.ComponentModel;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

/// <summary>
/// An opened database: its tables, and the diagram of the whole database or of one table and its neighbors.
/// A large database opens without diagram, until the user chooses what to show.
/// Both are renewed after each analysis, even one started from another page.
/// </summary>
public sealed class WorkspaceAdapter : INotifyPropertyChanged, IDisposable
{
    private IDatabase _database;
    private AnalysisAdapter _analysis;
    private DiagramAdapter _diagrams;
    private bool _isAnalyzed;
    private int _lastLoading;
    private int _lastRequest;
    private IDatabaseStructure? _structure;
    private IList<TableItemAdapter> _tables = [];
    private TableItemAdapter? _selectedTable;
    private bool _isEntireDatabase;
    private IExploration? _exploration;
    private IExploration? _shownExploration;
    private int _levels;
    private int _shownLevels;
    private IDiagramOptions? _options;
    private IDiagramOptions? _shownOptions;
    private int _tableCount;
    private string _search = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gives the reason why a new diagram cannot be shown.</summary>
    public event Action<string>? DiagramFailed;

    public WorkspaceAdapter(IDatabase database, bool isAnalyzed, AnalysisAdapter analysis, DiagramAdapter diagrams)
    {
        _database = database;
        _isAnalyzed = isAnalyzed;
        _analysis = analysis;
        _diagrams = diagrams;
        _levels = AvailableLevels[0];
        _analysis.Completed += RenewStructure;
    }

    public string Name => _database.Name;

    /// <summary>The diagram shown at this moment, or null.</summary>
    public IDatabaseDiagram? Diagram { get; set; }

    /// <summary>Name of the diagram shown at this moment.</summary>
    public string DiagramName => _shownExploration is null ? Name : $"{Name} - {_shownExploration.StartTable.Name}";

    public object? Viewer => Diagram?.Viewer;

    public bool CanSave => Diagram is not null;

    public bool CanAnalyze => !_analysis.IsRunning(_database);

    /// <summary>Number of tables in the diagram shown at this moment.</summary>
    public string TableCount => Diagram is null ? "" : GetCountText(_tableCount);

    /// <summary>Whether a table or the entire database is chosen. The options of the diagram wait for this choice.</summary>
    public bool HasSelection => _isEntireDatabase || _selectedTable is not null;

    #region Levels

    public IList<int> AvailableLevels => _diagrams.AvailableLevels;

    /// <summary>Number of levels of neighbors around the selected table. A new value forgets the tables expanded one by one.</summary>
    public int Levels
    {
        get => _levels;
        set
        {
            if (!CanChangeLevels || value == _levels)
                return;

            _levels = value;
            _exploration = Explore(_selectedTable);
            ShowSelection();
        }
    }

    public bool CanChangeLevels => _selectedTable is not null;

    #endregion

    #region Options

    public IList<DiagramLayoutEnum> AvailableLayouts { get; set; } = Enum.GetValues<DiagramLayoutEnum>();

    public DiagramLayoutEnum Layout
    {
        get => _options?.Layout ?? AvailableLayouts[0];
        set => ChangeOptions(value, ShowTypes);
    }

    /// <summary>Whether the tables show the type of their columns.</summary>
    public bool ShowTypes
    {
        get => _options?.ShowTypes ?? true;
        set => ChangeOptions(Layout, value);
    }

    private void ChangeOptions(DiagramLayoutEnum layout, bool showTypes)
    {
        if (!HasSelection || (layout == Layout && showTypes == ShowTypes))
            return;

        _options = _diagrams.CreateOptions(layout, showTypes);
        ShowSelection();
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

    public IList<TableItemAdapter> MatchingTables { get; set; } = [];

    public bool HasNoMatch => _tables.Count > 0 && MatchingTables.Count == 0;

    public bool IsEntireDatabase => _isEntireDatabase;

    /// <summary>Shows a table and its neighbors, or the entire database when the table is null.</summary>
    public void Show(TableItemAdapter? table)
    {
        Select(table, table is null);
        _exploration = Explore(table);
        ShowSelection();
    }

    private IExploration? Explore(TableItemAdapter? table) =>
        table is null ? null : _diagrams.Exploration.Start(table.Table, _levels);

    // A table of the diagram adds its neighbors, or removes the ones it added.
    private void ToggleTable(string tableId)
    {
        // The diagram on the screen no longer matches the choice of the user, for example after an analysis.
        if (_exploration is null || _exploration.StartTable != _shownExploration?.StartTable
            || _diagrams.Exploration.Toggle(_structure!, _exploration, tableId) is not { } exploration)
            return;

        _exploration = exploration;
        ShowSelection(tableId);
    }

    private async void ShowSelection(string? clickedTableId = null)
    {
        var name = _selectedTable?.Name ?? Name;
        if (await LoadDiagramAsync(clickedTableId) is { } error)
            DiagramFailed?.Invoke($"The diagram for \"{name}\" could not be shown: {error}");
    }

    private void Select(TableItemAdapter? table, bool isEntireDatabase)
    {
        _isEntireDatabase = isEntireDatabase;
        _selectedTable?.IsSelected = false;
        _selectedTable = table;
        _selectedTable?.IsSelected = true;
        NotifyChange();
    }

    private void ShowTables(IDatabaseStructure structure, bool isLarge)
    {
        _structure = structure;
        var hasSeveralSchemas = structure.Schemas.Count(schema => schema.Tables.Count > 0) > 1;
        _tables = structure.Schemas.SelectMany(schema => schema.Tables)
            .Select(table => new TableItemAdapter
            {
                Table = table,
                Name = hasSeveralSchemas ? $"{table.SchemaName}.{table.Name}" : table.Name
            })
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        // A small database is shown entirely when nothing is chosen, or when the chosen table no longer exists.
        _exploration = _exploration is null ? null : _diagrams.Exploration.Renew(structure, _exploration);
        var table = Find(_exploration?.StartTable);
        Select(table, table is null && (_isEntireDatabase || !isLarge));
        ShowMatchingTables();
    }

    private TableItemAdapter? Find(ITable? table) => _tables.FirstOrDefault(item => item.Table == table);

    private void ShowMatchingTables()
    {
        var search = Search.Trim();
        MatchingTables = _tables.Where(item => item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)).ToList();
        NotifyChange();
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
            if (_structure is not null)
                return $"{GetCountText(_tables.Count)}. Choose a table to explore its neighbors, or open the entire database.";

            return _isAnalyzed
                ? "The diagram could not be shown."
                : "This database has not been analyzed yet. Select Analyze to read its structure.";
        }
    }

    /// <returns>The reason of the failure, or null when the database can be shown.</returns>
    public Task<string?> OpenAsync() => _isAnalyzed ? LoadAsync() : Task.FromResult<string?>(null);

    public async Task AnalyzeAsync()
    {
        var analysis = _analysis.AnalyzeAsync(_database);
        NotifyChange();
        await analysis;
    }

    /// <returns>The reason of the failure, or null when the file is written.</returns>
    public Task<string?> SaveAsync(IDatabaseDiagram diagram, string path) => _diagrams.SaveAsync(diagram, path);

    public void Dispose()
    {
        _analysis.Completed -= RenewStructure;
        _lastLoading++;
        _lastRequest++;
        ReplaceDiagram(null);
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
        var (structure, isLarge, levels, options, error) = await _diagrams.LoadAsync(_database);

        // The page is closed or waits for a more recent structure.
        if (loading != _lastLoading)
            return null;
        if (structure is null)
            return error;

        // The user may have changed these values since the first loading.
        if (_structure is null)
        {
            _levels = levels;
            _options = options;
        }

        var previousTable = _selectedTable;
        ShowTables(structure, isLarge);
        if (!HasSelection)
        {
            ClearDiagram();
            if (previousTable is not null)
                DiagramFailed?.Invoke($"Table \"{previousTable.Name}\" no longer exists. Choose another table.");
            return null;
        }

        error = await LoadDiagramAsync();
        if (error is null && previousTable is not null && _selectedTable is null)
            DiagramFailed?.Invoke($"Table \"{previousTable.Name}\" no longer exists. The entire database is shown.");
        return error;
    }

    // The previous diagram stays until the new one is ready.
    private async Task<string?> LoadDiagramAsync(string? clickedTableId = null)
    {
        var request = ++_lastRequest;
        var name = _selectedTable?.Name ?? Name;
        var exploration = _exploration;
        var levels = _levels;
        var options = _options!;
        var content = _diagrams.Exploration.GetContent(_structure!, exploration);
        var (diagram, error) = await _diagrams.GenerateAsync(name, content, options);

        // After a click, the same viewer continues, so the user keeps their bearings.
        var continuedViewer = clickedTableId is null ? null : Viewer as IExplorableViewer;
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
            _levels = _shownLevels;
            _options = _shownOptions ?? options;
            _exploration = _shownExploration is null ? null : _diagrams.Exploration.Renew(_structure!, _shownExploration);
            Select(Find(_exploration?.StartTable), Diagram is not null && _shownExploration is null);
            return error;
        }

        _shownExploration = exploration;
        _shownLevels = levels;
        _shownOptions = options;
        _tableCount = content.Structure.Schemas.Sum(schema => schema.Tables.Count);
        ShowDiagram(diagram, content.ExplorableTables, continuedViewer, clickedTableId);
        return null;
    }

    private void ShowDiagram(IDatabaseDiagram diagram, IList<string> explorableTables, IExplorableViewer? continuedViewer, string? clickedTableId)
    {
        if (continuedViewer is not null)
        {
            continuedViewer.ClickableTables = explorableTables;
            continuedViewer.Show(diagram.Text, clickedTableId!);
            diagram.Viewer = continuedViewer;
        }
        else if (diagram.Viewer is IExplorableViewer viewer)
        {
            viewer.ClickableTables = explorableTables;
            viewer.TableClicked += ToggleTable;
        }

        ReplaceDiagram(diagram);
    }

    private void ClearDiagram()
    {
        // A diagram still being generated is ignored.
        _lastRequest++;
        _shownExploration = null;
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
    private void NotifyChange() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
}
