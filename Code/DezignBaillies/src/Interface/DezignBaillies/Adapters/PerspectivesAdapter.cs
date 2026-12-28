using System.Collections.ObjectModel;
using System.ComponentModel;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

/// <summary>The perspectives of an opened database, and the one that the user is creating.</summary>
public sealed class PerspectivesAdapter(IDatabase database, IPerspectiveService perspectives) : INotifyPropertyChanged
{
    private IList<TableItemAdapter> _allTables = [];
    private string _name = "";
    private string? _notice;
    private bool _isSaving;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The user wants to see a perspective.</summary>
    public event Action<PerspectiveItemAdapter>? Opened;

    /// <summary>The creation starts, ends, or its tables change.</summary>
    public event Action? SelectionChanged;

    /// <summary>Title of the tab. The number of tables is visible while the user adds them from another tab.</summary>
    public string Title => IsCreating ? $"Perspectives ({Tables.Count})" : "Perspectives";

    public IList<PerspectiveItemAdapter> Items { get; set; } = [];

    /// <summary>Text shown in place of an empty list.</summary>
    public string ListMessage { get; set; } = "";

    public bool IsCreating { get; set; }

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

    /// <summary>Tables of the new perspective, in the order chosen by the user.</summary>
    public IList<TableItemAdapter> Tables { get; set; } = new ObservableCollection<TableItemAdapter>();

    /// <summary>What prevents the new perspective from being saved, or what just happened to it.</summary>
    public string Message => _notice ?? GetError() ?? "";

    public bool CanSave => IsCreating && !_isSaving && GetError() is null;

    /// <summary>Whether something is lost when the creation is canceled.</summary>
    public bool HasChanges => IsCreating && (Tables.Count > 0 || Name.Trim().Length > 0);

    public async Task LoadAsync()
    {
        try
        {
            Items = (await perspectives.GetAllAsync(database)).Select(CreateItem).ToList();
            ListMessage = Items.Count == 0 ? "No perspectives yet." : "";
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
        IsCreating = true;
        NotifySelection();
    }

    public void Cancel()
    {
        IsCreating = false;
        _name = "";
        _notice = null;
        Tables.Clear();
        NotifySelection();
    }

    public void Add(TableItemAdapter table)
    {
        if (!table.CanAdd)
            return;

        Tables.Add(table);
        _notice = null;
        NotifySelection();
    }

    public void Remove(TableItemAdapter table)
    {
        Tables.Remove(table);
        _notice = null;
        NotifySelection();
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
            (perspective, _notice) = await perspectives.AddAsync(database, Name, Tables.Select(item => item.Table).ToList());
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
        Items = Items.Append(saved).OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        ListMessage = "";
        Cancel();
        Open(saved);
    }

    /// <summary>Each analysis creates new tables. The ones that no longer exist leave the new perspective.</summary>
    public void RenewTables(IList<TableItemAdapter> tables)
    {
        var previous = Tables.ToList();
        _allTables = tables;
        Tables.Clear();
        foreach (var item in previous.Select(item => Find(item.Table)).OfType<TableItemAdapter>())
            Tables.Add(item);

        var missing = previous.Count - Tables.Count;
        if (missing > 0)
            _notice = $"{(missing == 1 ? "1 table no longer exists and was" : $"{missing} tables no longer exist and were")} removed.";
        NotifySelection();
    }

    private TableItemAdapter? Find(ITable table) =>
        _allTables.FirstOrDefault(item => item.Table.SchemaName == table.SchemaName && item.Table.Name == table.Name);

    private static PerspectiveItemAdapter CreateItem(IPerspective perspective) =>
        new() { Perspective = perspective, Name = perspective.Name };

    private string? GetError() => perspectives.GetError(Name, Tables.Count, Items.Select(item => item.Perspective).ToList());

    private void NotifySelection()
    {
        foreach (var item in _allTables)
            item.CanAdd = IsCreating && !Tables.Contains(item);

        NotifyChange();
        SelectionChanged?.Invoke();
    }

    // An empty name refreshes every property.
    private void NotifyChange() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
}
