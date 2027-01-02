using System.Collections.ObjectModel;
using System.ComponentModel;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>The perspectives of an opened database, and the one that the user creates or modifies.</summary>
public sealed class PerspectivesViewModel(IDatabase database, IPerspectiveService perspectives, IDisplayModelService displayModels) : INotifyPropertyChanged
{
    private IList<TableItemViewModel> _allTables = [];
    private string _name = "";
    private string? _notice;
    private string _search = "";
    private string? _readingError;
    private bool _isSaving;
    private PerspectiveItemViewModel? _edited;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The user wants to see a perspective.</summary>
    public event Action<PerspectiveItemViewModel>? Opened;

    /// <summary>A perspective no longer exists.</summary>
    public event Action<PerspectiveItemViewModel>? Deleted;

    /// <summary>The edition starts, ends, or its tables change.</summary>
    public event Action? SelectionChanged;

    /// <summary>Title of the block, with the number of tables during the edition.</summary>
    public string Title => !IsEditing ? "My perspectives" : $"{(_edited is null ? "New" : "Edit")} perspective ({Tables.Count})";

    /// <summary>The saved perspective that the user modifies, or null.</summary>
    public PerspectiveItemViewModel? Edited => _edited;

    public IList<PerspectiveItemViewModel> Items { get; set; } = [];

    /// <summary>Set by the search of the objects.</summary>
    public string Search
    {
        get => _search;
        set
        {
            _search = value;
            NotifyChange();
        }
    }

    /// <summary>The saved perspectives that the search finds.</summary>
    public IList<PerspectiveItemViewModel> MatchingItems
    {
        get
        {
            var words = Search.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return Items.Where(item => words.All(word => item.Name.Contains(word, StringComparison.OrdinalIgnoreCase))).ToList();
        }
    }

    /// <summary>Text shown in place of an empty list.</summary>
    public string ListMessage => _readingError ?? (Items.Count == 0 ? "No perspectives yet." : MatchingItems.Count == 0 ? "No perspectives match your search." : "");

    /// <summary>Whether the user creates or modifies a perspective. The list is then hidden, so only one is edited at a time.</summary>
    public bool IsEditing { get; set; }

    public bool CanStart => !IsEditing;

    public string Name
    {
        get => _name;
        set
        {
            _name = value;
            _notice = null;
            NotifyChange();
        }
    }

    /// <summary>Tables of the edited perspective, in the order chosen by the user.</summary>
    public IList<PerspectiveTableViewModel> Tables { get; set; } = new ObservableCollection<PerspectiveTableViewModel>();

    public bool HasNoTable => Tables.Count == 0;

    /// <summary>
    /// Favorite columns of the edited perspective. They are saved or forgotten with its other changes.
    /// The ones of a removed table stay, because this table may return.
    /// </summary>
    public ISet<(string? SchemaName, string TableName, string ColumnName)> FavoriteColumns { get; set; } = new HashSet<(string? SchemaName, string TableName, string ColumnName)>();

    /// <summary>What prevents the perspective from being saved, or what just happened to it.</summary>
    public string Message => _notice ?? GetError() ?? "";

    public bool CanSave => IsEditing && !_isSaving && GetError() is null;

    /// <summary>Whether something is lost when the edition is canceled.</summary>
    public bool HasChanges => IsEditing
        && (Name.Trim() != (_edited?.Name ?? "") || !GetTableNames().SequenceEqual(_edited?.Perspective.Tables ?? [])
            || !FavoriteColumns.SetEquals(_edited?.Perspective.FavoriteColumns ?? FavoriteColumns));

    public string DiscardQuestion => _edited is null
        ? "The new perspective is not saved. Do you want to discard it?"
        : $"The changes to the perspective \"{_edited.Name}\" are not saved. Do you want to discard them?";

    /// <returns>The question to ask before a deletion, or the reason why the other databases concerned are unknown.</returns>
    public async Task<(string? Question, string? Error)> GetDeleteQuestionAsync(PerspectiveItemViewModel item)
    {
        try
        {
            var names = await displayModels.GetSharedNamesAsync(database);
            var question = $"Do you want to delete the perspective \"{item.Name}\"? The tables of the database are not affected.";
            return (names.Count == 0 ? question : $"{question} It will also disappear from {string.Join(", ", names.Select(name => $"\"{name}\""))}.", null);
        }
        catch (Exception error)
        {
            return (null, error.Message);
        }
    }

    public async Task LoadAsync()
    {
        try
        {
            Items = (await perspectives.GetAllAsync(database)).Select(CreateItem).ToList();
            _readingError = null;
        }
        catch (Exception error)
        {
            // Entity Framework reports a storage problem with several types of exception.
            _readingError = $"The perspectives could not be read: {error.Message}";
        }

        NotifyChange();
    }

    public void Open(PerspectiveItemViewModel item) => Opened?.Invoke(item);

    /// <summary>The tables and the favorite columns of the perspective being edited, otherwise of the given one. Null when the item is not a perspective.</summary>
    public (IList<(string? SchemaName, string TableName)> Tables, ISet<(string? SchemaName, string TableName, string ColumnName)> FavoriteColumns)? GetFavorites(ListItemViewModel? item) =>
        IsEditing ? (GetTableNames(), FavoriteColumns)
        : item is PerspectiveItemViewModel { Perspective: var perspective } ? (perspective.Tables, perspective.FavoriteColumns)
        : null;

    /// <summary>Returns the tables of a perspective that exist in a structure.</summary>
    public IList<ITable> FindTables(IDatabaseStructure structure, PerspectiveItemViewModel item) =>
        perspectives.FindTables(structure, item.Perspective);

    public void Start()
    {
        IsEditing = true;
        NotifySelection();
    }

    /// <summary>Opens a saved perspective to modify it.</summary>
    public void Edit(PerspectiveItemViewModel item)
    {
        _edited = item;
        _name = item.Name;
        IsEditing = true;
        FavoriteColumns.UnionWith(item.Perspective.FavoriteColumns);
        foreach (var (schemaName, tableName) in item.Perspective.Tables)
            Tables.Add(CreateTable(schemaName, tableName));

        if (!item.IsSelected && Exists(item))
            Open(item);
        NotifySelection();
    }

    /// <summary>Forgets the changes. A modified perspective is shown again as it was saved.</summary>
    public void Cancel() => Close(_edited is not null && Exists(_edited) ? _edited : null);

    // The next perspective is opened first, so the diagram is not drawn without any table in the meantime.
    private void Close(PerspectiveItemViewModel? next)
    {
        IsEditing = false;
        _edited = null;
        _name = "";
        _notice = null;
        Tables.Clear();
        FavoriteColumns.Clear();
        if (next is not null)
            Open(next);
        NotifySelection();
    }

    private bool Exists(PerspectiveItemViewModel item) =>
        item.Perspective.Tables.Any(table => !CreateTable(table.SchemaName, table.TableName).IsMissing);

    public void Add(TableItemViewModel table) => Add([table]);

    private void Add(IList<TableItemViewModel> tables)
    {
        var newTables = tables.Where(table => table.CanAdd).ToList();
        if (newTables.Count == 0)
            return;

        foreach (var table in newTables)
            Tables.Add(CreateTable(table.Table.SchemaName, table.Table.Name));
        _notice = null;
        NotifySelection();
    }

    public void Remove(PerspectiveTableViewModel table) => Remove([table]);

    private void Remove(IList<PerspectiveTableViewModel> tables)
    {
        foreach (var table in tables)
            Tables.Remove(table);
        _notice = null;
        NotifySelection();
    }

    /// <summary>Adds a table, or all the tables of a view or of a stored procedure. When they are already added, removes them.</summary>
    public void Toggle(AddableItemViewModel item)
    {
        var tables = item is DependentItemViewModel source ? source.Tables ?? [] : [(TableItemViewModel)item];
        if (item.IsAdded)
            Remove(Tables.Where(table => table.Table is not null && tables.Contains(table.Table)).ToList());
        else
            Add(tables);
    }

    /// <summary>Changes a favorite column of the edited perspective.</summary>
    public void MarkFavorite((string? SchemaName, string TableName, string ColumnName) column, bool isFavorite)
    {
        if (isFavorite)
            FavoriteColumns.Add(column);
        else
            FavoriteColumns.Remove(column);
        _notice = null;
        NotifyChange();
    }

    /// <summary>Saves at once a favorite column of a perspective that is not edited.</summary>
    /// <returns>The reason of the failure, or null when the choice is saved.</returns>
    public async Task<string?> SaveFavoriteAsync(IPerspective perspective, (string? SchemaName, string TableName, string ColumnName) column, bool isFavorite)
    {
        try
        {
            await perspectives.SaveFavoriteAsync(database, perspective, column, isFavorite);
            return null;
        }
        catch (Exception error)
        {
            return error.Message;
        }
    }

    public async Task SaveAsync()
    {
        if (!CanSave)
            return;

        _isSaving = true;
        NotifyChange();
        IPerspective? perspective = null;
        try
        {
            (perspective, _notice) = await perspectives.SaveAsync(database, _edited?.Perspective, Name, GetTableNames(), FavoriteColumns.ToHashSet());
        }
        catch (Exception error)
        {
            _notice = $"The perspective could not be saved: {error.Message}";
        }

        _isSaving = false;
        if (perspective is null)
        {
            NotifyChange();
            return;
        }

        var saved = CreateItem(perspective);
        Items = Items.Where(item => item != _edited).Append(saved).OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        _readingError = null;
        Close(saved);
    }

    /// <returns>The reason of the failure, or null when the perspective is deleted.</returns>
    public async Task<string?> DeleteAsync(PerspectiveItemViewModel item)
    {
        try
        {
            await perspectives.DeleteAsync(database, item.Perspective);
        }
        catch (Exception error)
        {
            return error.Message;
        }

        Items = Items.Where(other => other != item).ToList();
        _readingError = null;
        NotifyChange();
        Deleted?.Invoke(item);
        return null;
    }

    /// <summary>Each analysis creates new tables. The edited perspective keeps the ones that this database does not have, marked as missing.</summary>
    public void RenewTables(IList<TableItemViewModel> tables)
    {
        var names = GetTableNames();
        _allTables = tables;
        Tables.Clear();
        foreach (var (schemaName, tableName) in names)
            Tables.Add(CreateTable(schemaName, tableName));

        NotifySelection();
    }

    /// <summary>Tables of the edited perspective, by schema and name.</summary>
    public IList<(string? SchemaName, string TableName)> GetTableNames() =>
        Tables.Select(table => (table.SchemaName, table.TableName)).ToList();

    private PerspectiveTableViewModel CreateTable(string? schemaName, string tableName)
    {
        var table = _allTables.FirstOrDefault(item => item.Table.SchemaName == schemaName && item.Table.Name == tableName);
        var isOnlySchema = _allTables.All(item => item.Table.SchemaName == schemaName);
        return new PerspectiveTableViewModel
        {
            SchemaName = schemaName,
            TableName = tableName,
            Table = table,
            Name = table?.Name ?? (isOnlySchema || schemaName is null ? tableName : $"{schemaName}.{tableName}")
        };
    }

    private static PerspectiveItemViewModel CreateItem(IPerspective perspective) =>
        new() { Perspective = perspective, Name = perspective.Name };

    private string? GetError() => perspectives.GetError(Name, Tables.Count,
        Items.Where(item => item != _edited).Select(item => item.Perspective).ToList());

    private void NotifySelection()
    {
        var chosenTables = Tables.Select(table => table.Table).ToHashSet();
        foreach (var item in _allTables)
        {
            item.IsAdded = chosenTables.Contains(item);
            item.CanAdd = IsEditing && !item.IsAdded;
        }

        NotifyChange();
        SelectionChanged?.Invoke();
    }

    // An empty name refreshes every property.
    private void NotifyChange() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
}
