using System.Collections.ObjectModel;
using System.ComponentModel;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

/// <summary>The perspectives of an opened database, and the one that the user creates or modifies.</summary>
public sealed class PerspectivesAdapter(IDatabase database, IPerspectiveService perspectives) : INotifyPropertyChanged
{
    private IList<TableItemAdapter> _allTables = [];
    private string _name = "";
    private string? _notice;
    private bool _isSaving;
    private PerspectiveItemAdapter? _edited;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The user wants to see a perspective.</summary>
    public event Action<PerspectiveItemAdapter>? Opened;

    /// <summary>A perspective no longer exists.</summary>
    public event Action<PerspectiveItemAdapter>? Deleted;

    /// <summary>The edition starts, ends, or its tables change.</summary>
    public event Action? SelectionChanged;

    /// <summary>Name of the tab, with the number of tables during the edition.</summary>
    public string Title => IsEditing ? $"Perspectives ({Badge})" : "Perspectives";

    /// <summary>The number of tables stays visible while the user adds them from another tab. Null without edition.</summary>
    public string? Badge => IsEditing ? $"{Tables.Count}" : null;

    /// <summary>The saved perspective that the user modifies, or null.</summary>
    public PerspectiveItemAdapter? Edited => _edited;

    public IList<PerspectiveItemAdapter> Items { get; set; } = [];

    /// <summary>Text shown in place of an empty list.</summary>
    public string ListMessage { get; set; } = "";

    /// <summary>Whether the user creates or modifies a perspective. The list is then hidden, so only one is edited at a time.</summary>
    public bool IsEditing { get; set; }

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
    public IList<PerspectiveTableAdapter> Tables { get; set; } = new ObservableCollection<PerspectiveTableAdapter>();

    /// <summary>What prevents the perspective from being saved, or what just happened to it.</summary>
    public string Message => _notice ?? GetError() ?? "";

    public bool CanSave => IsEditing && !_isSaving && GetError() is null;

    /// <summary>Whether something is lost when the edition is canceled.</summary>
    public bool HasChanges => IsEditing
        && (Name.Trim() != (_edited?.Name ?? "") || !GetTableNames().SequenceEqual(_edited?.Perspective.Tables ?? []));

    public string DiscardQuestion => _edited is null
        ? "The new perspective is not saved. Do you want to discard it?"
        : $"The changes to the perspective \"{_edited.Name}\" are not saved. Do you want to discard them?";

    public async Task LoadAsync()
    {
        try
        {
            ShowItems((await perspectives.GetAllAsync(database)).Select(CreateItem).ToList());
        }
        catch (Exception error)
        {
            // Entity Framework reports a storage problem with several types of exception.
            ListMessage = $"The perspectives could not be read: {error.Message}";
        }

        NotifyChange();
    }

    public void Open(PerspectiveItemAdapter item) => Opened?.Invoke(item);

    /// <summary>Returns the tables of a perspective that exist in a structure.</summary>
    public IList<ITable> FindTables(IDatabaseStructure structure, PerspectiveItemAdapter item) =>
        perspectives.FindTables(structure, item.Perspective);

    public void Start()
    {
        IsEditing = true;
        NotifySelection();
    }

    /// <summary>Opens a saved perspective to modify it.</summary>
    public void Edit(PerspectiveItemAdapter item)
    {
        _edited = item;
        _name = item.Name;
        IsEditing = true;
        foreach (var (schemaName, tableName) in item.Perspective.Tables)
            Tables.Add(CreateTable(schemaName, tableName));

        if (!item.IsSelected && Exists(item))
            Open(item);
        NotifySelection();
    }

    /// <summary>Forgets the changes. A modified perspective is shown again as it was saved.</summary>
    public void Cancel() => Close(_edited is not null && Exists(_edited) ? _edited : null);

    // The next perspective is opened first, so the diagram is not drawn without any table in the meantime.
    private void Close(PerspectiveItemAdapter? next)
    {
        IsEditing = false;
        _edited = null;
        _name = "";
        _notice = null;
        Tables.Clear();
        if (next is not null)
            Open(next);
        NotifySelection();
    }

    private bool Exists(PerspectiveItemAdapter item) =>
        item.Perspective.Tables.Any(table => !CreateTable(table.SchemaName, table.TableName).IsMissing);

    public void Add(TableItemAdapter table) => Add([table]);

    private void Add(IList<TableItemAdapter> tables)
    {
        var newTables = tables.Where(table => table.CanAdd).ToList();
        if (newTables.Count == 0)
            return;

        foreach (var table in newTables)
            Tables.Add(CreateTable(table.Table.SchemaName, table.Table.Name));
        _notice = null;
        NotifySelection();
    }

    public void Remove(PerspectiveTableAdapter table) => Remove([table]);

    private void Remove(IList<PerspectiveTableAdapter> tables)
    {
        foreach (var table in tables)
            Tables.Remove(table);
        _notice = null;
        NotifySelection();
    }

    /// <summary>Adds a table, or all the tables of a view or of a stored procedure. When they are already added, removes them.</summary>
    public void Toggle(AddableItemAdapter item)
    {
        var tables = item is DependentItemAdapter source ? source.Tables ?? [] : [(TableItemAdapter)item];
        if (item.IsAdded)
            Remove(Tables.Where(table => table.Table is not null && tables.Contains(table.Table)).ToList());
        else
            Add(tables);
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
            (perspective, _notice) = await perspectives.SaveAsync(database, _edited?.Perspective, Name, GetTableNames());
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
        ShowItems(Items.Where(item => item != _edited).Append(saved).OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToList());
        Close(saved);
    }

    /// <returns>The reason of the failure, or null when the perspective is deleted.</returns>
    public async Task<string?> DeleteAsync(PerspectiveItemAdapter item)
    {
        try
        {
            await perspectives.DeleteAsync(database, item.Perspective);
        }
        catch (Exception error)
        {
            return error.Message;
        }

        ShowItems(Items.Where(other => other != item).ToList());
        NotifyChange();
        Deleted?.Invoke(item);
        return null;
    }

    /// <summary>Each analysis creates new tables. The edited perspective keeps the ones that no longer exist, marked as missing.</summary>
    public void RenewTables(IList<TableItemAdapter> tables)
    {
        var names = GetTableNames();
        _allTables = tables;
        Tables.Clear();
        foreach (var (schemaName, tableName) in names)
            Tables.Add(CreateTable(schemaName, tableName));

        NotifySelection();
    }

    private IList<(string SchemaName, string TableName)> GetTableNames() =>
        Tables.Select(table => (table.SchemaName, table.TableName)).ToList();

    private PerspectiveTableAdapter CreateTable(string schemaName, string tableName)
    {
        var table = _allTables.FirstOrDefault(item => item.Table.SchemaName == schemaName && item.Table.Name == tableName);
        var isOnlySchema = _allTables.All(item => item.Table.SchemaName == schemaName);
        return new PerspectiveTableAdapter
        {
            SchemaName = schemaName,
            TableName = tableName,
            Table = table,
            Name = table?.Name ?? (isOnlySchema ? tableName : $"{schemaName}.{tableName}")
        };
    }

    private void ShowItems(IList<PerspectiveItemAdapter> items)
    {
        Items = items;
        ListMessage = items.Count == 0 ? "No perspectives yet." : "";
    }

    private static PerspectiveItemAdapter CreateItem(IPerspective perspective) =>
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
