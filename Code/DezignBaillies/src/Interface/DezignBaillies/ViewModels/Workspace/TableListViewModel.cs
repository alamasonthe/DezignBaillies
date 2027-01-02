using System.ComponentModel;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>The tables of a database, with the list of what uses one of them.</summary>
/// <param name="objects">The views, the stored procedures and the functions, which may use the tables.</param>
public class TableListViewModel(IDiagramContentService contents, IObjectDependencyService dependencies, IList<DependentListViewModel> objects) : INotifyPropertyChanged
{
    private IDictionary<ITable, IList<ITableUsage>> _users = new Dictionary<ITable, IList<ITableUsage>>();

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Title of the tables among other objects.</summary>
    public static string Title { get; set; } = "Tables";

    /// <summary>All the tables, whatever the search.</summary>
    public IList<TableItemViewModel> Items { get; set; } = [];

    /// <summary>Takes the tables of a new analysis. The screen follows with <see cref="Refresh"/>, when the objects are known too.</summary>
    public void Renew(IDatabaseStructure structure)
    {
        var ids = contents.GetTableIds(structure);
        _users = dependencies.FindTableUsages(structure);
        Items = TableAdapter.CreateItems(structure, ids, _users);
    }

    public void Refresh()
    {
        // The list of a table that nothing uses any more is closed.
        TableUsages = TableUsages is null ? null : CreateTableUsages(Find(TableUsages.Table));
        NotifyChange();
    }

    /// <summary>What uses the table chosen by the user, shown in place of the tables, or null.</summary>
    public TableUsagesViewModel? TableUsages { get; set; }

    public bool HasTableUsages => TableUsages is not null;

    /// <summary>Whether the objects have their place, or give it to the users of a table.</summary>
    public bool AreObjectsShown => !HasTableUsages;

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
        TableUsages = CreateTableUsages(table);
        NotifyChange();
    }

    /// <summary>Goes back to the tables.</summary>
    public void HideUsers()
    {
        TableUsages = null;
        NotifyChange();
    }

    // Finds the same table, by schema and name, in the last analysis.
    private TableItemViewModel? Find(TableItemViewModel item) =>
        Items.FirstOrDefault(other => other.Table.SchemaName == item.Table.SchemaName && other.Table.Name == item.Table.Name);

    private TableUsagesViewModel? CreateTableUsages(TableItemViewModel? table)
    {
        if (table is null || !_users.TryGetValue(table.Table, out var tableUsers))
            return null;

        var users = tableUsers.ToDictionary(user => user.Source, user => user.Through);
        var names = objects.SelectMany(list => list.Items).ToDictionary(item => item.Source, item => item.Name);
        var rows = new List<object>();
        foreach (var list in objects)
        {
            var items = list.Items.Where(item => users.ContainsKey(item.Source))
                .Select(item => new TableUsageViewModel { Item = item, Through = users[item.Source] is { } through ? names[through] : null })
                .ToList();
            if (items.Count > 0)
                rows.AddRange([list.Title, .. items]);
        }

        return new TableUsagesViewModel { Table = table, Rows = rows };
    }

    // An empty name means all the properties.
    private void NotifyChange() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
}
