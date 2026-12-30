using System.ComponentModel;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>The tables of a database, with their search and the list of what uses one of them.</summary>
/// <param name="objects">The views, the stored procedures and the functions, which may use the tables.</param>
public class TableListViewModel(IDiagramContentService contents, IObjectDependencyService dependencies, IList<DependentListViewModel> objects) : INotifyPropertyChanged
{
    private string _search = "";
    private IDictionary<ITable, IList<ITableUser>> _users = new Dictionary<ITable, IList<ITableUser>>();

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>All the tables, even the ones that the search hides.</summary>
    public IList<TableItemViewModel> Items { get; set; } = [];

    /// <summary>Takes the tables of a new analysis. The screen follows with <see cref="Refresh"/>, when the objects are known too.</summary>
    public void Renew(IDatabaseStructure structure)
    {
        var ids = contents.GetTableIds(structure);
        _users = dependencies.FindUsers(structure);
        Items = TableAdapter.CreateItems(structure, ids, _users);
    }

    public void Refresh()
    {
        // The list of a table that nothing uses any more is closed.
        TableUsers = TableUsers is null ? null : CreateTableUsers(Find(TableUsers.Table));
        ShowMatchingTables();
    }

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

    public bool HasNoMatch => Items.Count > 0 && MatchingTables.Count == 0;

    private void ShowMatchingTables()
    {
        var search = Search.Trim();
        MatchingTables = Items.Where(item => item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)).ToList();
        NotifyChange();
    }

    /// <summary>What uses the table chosen by the user, shown in place of the tables, or null.</summary>
    public TableUsersViewModel? TableUsers { get; set; }

    /// <summary>Tells that the lists of users are perhaps incomplete, or null.</summary>
    public string? UsersNotice => objects.Sum(list => list.Items.Count(item => item.Tables is null)) switch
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

    // Finds the same table, by schema and name, in the last analysis.
    private TableItemViewModel? Find(TableItemViewModel item) =>
        Items.FirstOrDefault(other => other.Table.SchemaName == item.Table.SchemaName && other.Table.Name == item.Table.Name);

    private TableUsersViewModel? CreateTableUsers(TableItemViewModel? table)
    {
        if (table is null || !_users.TryGetValue(table.Table, out var tableUsers))
            return null;

        var users = tableUsers.ToDictionary(user => user.Source, user => user.Through);
        var names = objects.SelectMany(list => list.Items).ToDictionary(item => item.Source, item => item.Name);
        var rows = new List<object>();
        foreach (var list in objects)
        {
            var items = list.Items.Where(item => users.ContainsKey(item.Source))
                .Select(item => new TableUserViewModel { Item = item, Through = users[item.Source] is { } through ? names[through] : null })
                .ToList();
            if (items.Count > 0)
                rows.AddRange([list.Title, .. items]);
        }

        return new TableUsersViewModel { Table = table, Rows = rows };
    }

    // An empty name means all the properties.
    private void NotifyChange() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
}
