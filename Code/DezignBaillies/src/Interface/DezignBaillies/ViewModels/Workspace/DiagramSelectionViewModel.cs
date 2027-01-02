using System.ComponentModel;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Services;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>
/// What the user chooses to see in an opened database, from its lists: a table and its neighbors, the tables of a view, of a stored procedure,
/// of a function or of a perspective, or the entire database. The tables of the perspective being edited are always added.
/// </summary>
public sealed class DiagramSelectionViewModel : INotifyPropertyChanged, IDisposable
{
    private IDatabaseExplorationService _explorations;
    private IDiagramContentService _contents;
    private StatusService _status;
    private bool _isLarge;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The choice is another one, so the page must be refreshed.</summary>
    public event Action? Changed;

    /// <summary>
    /// The diagram must follow the choice. Gives the table that the user has just changed, or null,
    /// and whether the present diagram can stay when it already contains the same tables.
    /// </summary>
    public event Action<string?, bool>? DiagramRequested;

    /// <summary>Gives the reason why a choice cannot be shown.</summary>
    public event Action<string>? Failed;

    public DiagramSelectionViewModel(PerspectivesViewModel perspectives, IDatabaseExplorationService explorations, IDiagramContentService contents,
        IObjectDependencyService dependencies, StatusService status)
    {
        _explorations = explorations;
        _contents = contents;
        _status = status;
        Views = new DependentListViewModel("view", structure => structure.Views, dependencies);
        StoredProcedures = new DependentListViewModel("procedure", structure => structure.StoredProcedures, dependencies);
        Functions = new DependentListViewModel("function", structure => structure.Functions, dependencies);
        Tables = new TableListViewModel(contents, dependencies, [Views, StoredProcedures, Functions]);
        Perspectives = perspectives;
        Objects = new ObjectListViewModel(Tables, [Views, StoredProcedures, Functions], perspectives);
        Perspectives.Opened += Show;
        Perspectives.Deleted += Leave;
    }

    public TableListViewModel Tables { get; set; }

    public DependentListViewModel Views { get; set; }

    public DependentListViewModel StoredProcedures { get; set; }

    public DependentListViewModel Functions { get; set; }

    /// <summary>The tables, the views, the stored procedures and the functions in one list, with its search.</summary>
    public ObjectListViewModel Objects { get; set; }

    public PerspectivesViewModel Perspectives { get; set; }

    /// <summary>The last structure read from the database, or null.</summary>
    public IDatabaseStructure? Structure { get; set; }

    public bool HasStructure => Structure is not null;

    /// <summary>The chosen table, view, procedure, function or perspective, or null.</summary>
    public ListItemViewModel? Item { get; set; }

    /// <summary>The explored tables. Null without choice, and for the entire database.</summary>
    public IExploration? Exploration { get; set; }

    public bool IsEntireDatabase { get; set; }

    /// <summary>Whether tables, a view, a stored procedure, a perspective or the entire database are chosen. The options of the diagram wait for this choice.</summary>
    public bool HasSelection => IsEntireDatabase || Exploration is not null;

    /// <summary>Whether a perspective is chosen or being edited.</summary>
    public bool HasPerspective => Perspectives.IsEditing || Item is PerspectiveItemViewModel;

    /// <summary>Whether the diagram comes from a view, a stored procedure or a function.</summary>
    public bool HasSource => Item is DependentItemViewModel { HasTables: true };

    /// <summary>Prepares what the diagram of the present choice contains.</summary>
    public IDiagramContent CreateContent(ColumnDisplayEnum columns, ISet<(string? SchemaName, string TableName, string ColumnName)>? favorites) =>
        _contents.GetContent(Structure!, Exploration, columns, favorites, Perspectives.GetFavorites(Item), (Item as DependentItemViewModel)?.Source);

    #region Choices of the user

    /// <summary>
    /// Shows a table and its neighbors, or the entire database when the table is null.
    /// The tables of the perspective being edited stay visible.
    /// </summary>
    public void Show(TableItemViewModel? table)
    {
        Exploration = table is null ? null : Explore(_explorations.Start(table.Table));
        Select(table, table is null);
        DiagramRequested?.Invoke(null, false);
    }

    /// <summary>
    /// Shows the tables that a view, a stored procedure or a function uses and the links between them, without their neighbors.
    /// Without table, only its SQL text is shown.
    /// </summary>
    public void ShowTables(DependentItemViewModel item)
    {
        var hasDiagram = item.HasTables || GetEditedTables().Count > 0;
        Exploration = hasDiagram ? Explore(_explorations.Start(GetTables(item))) : null;
        Select(item, false);
        DiagramRequested?.Invoke(null, false);
        if (!hasDiagram)
            _status.Show($"\"{item.Name}\" has no diagram.");
    }

    private void Show(PerspectiveItemViewModel perspective)
    {
        var tables = Perspectives.FindTables(Structure!, perspective);
        if (tables.Count == 0)
        {
            Failed?.Invoke($"No table of the perspective \"{perspective.Name}\" exists in this database.");
            return;
        }

        // Only the tables of the perspective are shown, without their neighbors.
        // While it is edited, its list replaces its saved tables.
        Exploration = Explore(_explorations.Start(perspective == Perspectives.Edited ? [] : tables));
        Select(perspective, false);
        DiagramRequested?.Invoke(null, false);
    }

    /// <summary>Adds the neighbors of a table of the diagram, or removes the ones it added.</summary>
    public void Toggle(string tableId)
    {
        if (Exploration is null || Tables.Items.FirstOrDefault(item => item.Id == tableId) is not { } clicked
            || _explorations.Toggle(Structure!, Exploration, clicked.Table) is not { } exploration)
            return;

        Exploration = exploration;
        DiagramRequested?.Invoke(tableId, false);
    }

    /// <summary>Returns to the state of the opening: the entire database, or the invitation to choose when it is large.</summary>
    public void ShowOpening() => ShowOpening(!_isLarge);

    private void ShowOpening(bool isEntireDatabase)
    {
        Exploration = null;
        SelectExploration(null, isEntireDatabase);
        DiagramRequested?.Invoke(null, false);
    }

    // Without its perspective, the page returns to the state of its opening.
    private void Leave(PerspectiveItemViewModel perspective)
    {
        _status.Show($"Perspective \"{perspective.Name}\" deleted.");
        if (perspective == Item)
            ShowOpening();
    }

    private static IList<ITable> GetTables(DependentItemViewModel? item) => item?.Tables?.Select(table => table.Table).ToList() ?? [];

    #endregion

    #region Tables of the edited perspective

    /// <summary>The diagram always contains the tables of the perspective being edited, in addition to the explored ones.</summary>
    public void FollowEditedTables()
    {
        // The entire database already contains them.
        if (Structure is not null && !IsEntireDatabase)
            KeepEditedTables(Structure);
        Views.FollowTables();
        StoredProcedures.FollowTables();
        Functions.FollowTables();
    }

    private void KeepEditedTables(IDatabaseStructure structure)
    {
        var exploration = Exploration ?? Explore(_explorations.Start([]));
        var previous = Exploration?.KeptTables ?? [];
        var tables = GetEditedTables();
        var start = Item is not null && Item == Perspectives.Edited ? [] : exploration.StartTables;
        if (previous.SequenceEqual(tables) && start.Count == exploration.StartTables.Count)
            return;

        Exploration = _explorations.ChangeTables(structure, exploration, start, tables);
        if (Exploration is null)
        {
            // An empty list does not open the entire database while the user composes it.
            ShowOpening(!_isLarge && !Perspectives.IsEditing);
            return;
        }

        Changed?.Invoke();
        var changed = tables.Except(previous).LastOrDefault() ?? previous.Except(tables).LastOrDefault();
        DiagramRequested?.Invoke(Tables.Items.FirstOrDefault(item => item.Table == changed)?.Id ?? "", true);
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

    #endregion

    #region New structure and return to a previous choice

    /// <summary>Takes the structure of a new analysis, and finds the same choice in it.</summary>
    public void Renew(IDatabaseStructure structure, bool isLarge)
    {
        Structure = structure;
        _isLarge = isLarge;
        Tables.Renew(structure);
        Views.Renew(structure, Tables.Items);
        StoredProcedures.Renew(structure, Tables.Items);
        Functions.Renew(structure, Tables.Items);

        // A table of the perspective may exist again, and a view or a procedure may use other tables.
        if (Exploration is not null && Item is PerspectiveItemViewModel perspective && perspective != Perspectives.Edited)
            Exploration.StartTables = Perspectives.FindTables(structure, perspective);
        else if (Exploration is not null && Item is DependentItemViewModel item)
            Exploration.StartTables = GetTables(Find(item));
        else if (Item is DependentItemViewModel previous && Find(previous) is { HasTables: true } found)
            Exploration = Explore(_explorations.Start(GetTables(found)));

        // A small database is shown entirely when nothing is chosen, or when the chosen tables no longer exist.
        Exploration = Exploration is null ? null : _explorations.Renew(structure, Exploration);
        SelectExploration(Item, IsEntireDatabase || !isLarge);
        Perspectives.RenewTables(Tables.Items);
        Tables.Refresh();
        Objects.Renew();
        Changed?.Invoke();
    }

    /// <summary>Returns to a previous choice, which may come from an older structure.</summary>
    public void Return(ListItemViewModel? item, IExploration? exploration, bool isEntireDatabase)
    {
        Exploration = exploration is null ? null : _explorations.Renew(Structure!, exploration);
        SelectExploration(item, isEntireDatabase);
    }

    /// <summary>What to say when the present choice does not exist in the next structure, or null when nothing is chosen.</summary>
    public string? GetLossText() => Item switch
    {
        null => null,
        PerspectiveItemViewModel => $"No table of the perspective \"{Item.Name}\" exists any more.",
        DependentItemViewModel item => $"The {item.Kind} \"{item.Name}\" no longer exists, or its tables are not known.",
        _ => $"Table \"{Item.Name}\" no longer exists."
    };

    // Without exploration, nothing or the entire database is selected.
    // After an analysis, the previous table, view or procedure is replaced by the new one.
    private void SelectExploration(ListItemViewModel? item, bool isEntireDatabase)
    {
        if (Exploration is null)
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
                _ => Tables.Items.FirstOrDefault(table => table.Table == Exploration.StartTables.FirstOrDefault())
            }, false);
    }

    // Finds the same view, procedure or function in the last analysis.
    private DependentItemViewModel? Find(DependentItemViewModel item) => item.Source switch
    {
        IView => Views.Find(item),
        IFunction => Functions.Find(item),
        _ => StoredProcedures.Find(item)
    };

    #endregion

    private void Select(ListItemViewModel? item, bool isEntireDatabase)
    {
        IsEntireDatabase = isEntireDatabase;
        Item?.IsSelected = false;
        Item = item;
        Item?.IsSelected = true;
        Changed?.Invoke();
    }

    /// <summary>Refreshes every property on the screen.</summary>
    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));

    public void Dispose()
    {
        Perspectives.Opened -= Show;
        Perspectives.Deleted -= Leave;
    }
}
