using System.ComponentModel;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Services;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>
/// The right panel: the SQL text of the table, the view, the procedure or the function on the screen, and the data of a table or of a view.
/// The data are read only when their tab is visible.
/// </summary>
public sealed class ObjectContentViewModel : INotifyPropertyChanged, IDisposable
{
    private IDatabase _database;
    private PanelsViewModel _panels;
    private ObjectContentService _contents;
    private bool _prefersData;
    private ListItemViewModel? _awaited;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObjectContentViewModel(IDatabase database, PanelsViewModel panels, ObjectContentService contents)
    {
        _database = database;
        _panels = panels;
        _contents = contents;
        FirstRows = new FirstRowsViewModel(database, contents);
        _panels.Sql.PropertyChanged += FollowPanel;
    }

    public FirstRowsViewModel FirstRows { get; set; }

    /// <summary>The table, the view, the procedure or the function on the screen, or null.</summary>
    public ListItemViewModel? Item { get; set; }

    public string Name => Item?.Name ?? "";

    public string SqlTitle { get; set; } = "";

    public string SqlText { get; set; } = "";

    public bool HasSqlText => SqlText.Length > 0;

    /// <summary>Why the SQL text is missing or not complete, or null.</summary>
    public string? SqlNotice { get; set; }

    /// <summary>Whether the object has rows.</summary>
    public bool HasData => Item is TableItemViewModel or DependentItemViewModel { HasData: true };

    /// <summary>0 for the SQL text and 1 for the data. A procedure has no data, but the choice of the user returns with the next table.</summary>
    public int SelectedTab
    {
        get => HasData && _prefersData ? 1 : 0;
        set
        {
            _prefersData = value == 1;
            NotifyChange();
            ReadVisibleData();
        }
    }

    /// <param name="item">What the diagram shows. Only a table, a view, a procedure or a function has something in this panel.</param>
    public void Take(ListItemViewModel? item, IDatabaseStructure? structure)
    {
        var shown = item is TableItemViewModel or DependentItemViewModel ? item : null;
        if (shown == Item)
            return;

        FirstRows.Clear();
        Item = shown;
        (SqlTitle, SqlText, SqlNotice) = shown switch
        {
            TableItemViewModel table => GetTableText(table, structure!),
            DependentItemViewModel dependent => (dependent.SqlTitle, dependent.SqlText, dependent.SqlNotice),
            _ => ("", "", null)
        };
        if (shown is not null && _awaited == shown)
            OpenData();
        if (shown is not null)
            _awaited = null;
        NotifyChange();
        ReadVisibleData();
    }

    /// <summary>Shows the data of this table or view, now or as soon as it is on the screen.</summary>
    /// <returns>False when it is not on the screen yet.</returns>
    public bool ShowData(ListItemViewModel item)
    {
        if (item != Item)
        {
            _awaited = item;
            return false;
        }

        OpenData();
        NotifyChange();
        ReadVisibleData();
        return true;
    }

    private void OpenData()
    {
        _prefersData = true;
        _panels.Open(_panels.Sql);
    }

    private (string Title, string Text, string? Notice) GetTableText(TableItemViewModel item, IDatabaseStructure structure)
    {
        var (script, error) = _contents.WriteTableCreation(_database, item.Table, structure);
        return ($"SQL of the table {item.Name}", script ?? "", error ?? structure.TextsError);
    }

    private void FollowPanel(object? sender, PropertyChangedEventArgs e) => ReadVisibleData();

    private async void ReadVisibleData()
    {
        if (SelectedTab == 1 && _panels.Sql.IsShown && FirstRows.Source != Item)
            await FirstRows.ReadAsync(Item!);
    }

    // An empty name refreshes every property.
    private void NotifyChange() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));

    public void Dispose()
    {
        _panels.Sql.PropertyChanged -= FollowPanel;
        FirstRows.Clear();
    }
}
