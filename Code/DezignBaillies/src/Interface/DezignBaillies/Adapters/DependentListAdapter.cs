using System.ComponentModel;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

/// <summary>The views, the stored procedures or the functions of an opened database. The user chooses one to see its tables.</summary>
public sealed class DependentListAdapter(
    string kind, Func<ISchema, IEnumerable<IDependentObject>> getObjects, IDatabaseExplorationService exploration) : INotifyPropertyChanged
{
    private IList<DependentItemAdapter> _items = [];
    private string _search = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Whether the last analysis found some of these objects.</summary>
    public bool HasItems => _items.Count > 0;

    public string SearchLabel => $"Search {kind}s";

    public string NoMatchText => $"No {kind}s match your search.";

    public string Search
    {
        get => _search;
        set
        {
            _search = value;
            ShowMatchingItems();
        }
    }

    public IList<DependentItemAdapter> MatchingItems { get; set; } = [];

    public bool HasNoMatch => HasItems && MatchingItems.Count == 0;

    /// <summary>Why some objects cannot be shown, or null when the tables of all of them are known.</summary>
    public string? Notice
    {
        get
        {
            var unknown = _items.Where(item => item.Tables is null).ToList();
            if (unknown.Count == 0)
                return null;

            // Only an analysis older than this feature gives no reason.
            return unknown.Any(item => item.Source.DependenciesError is null)
                ? $"The tables used by some {kind}s are not known. Select Analyze to read them."
                : $"The tables used by some {kind}s cannot be read. Point to a {kind} to see the reason.";
        }
    }

    /// <summary>Each analysis creates new objects and new tables.</summary>
    public void Renew(IDatabaseStructure structure, IList<TableItemAdapter> tables)
    {
        var items = tables.ToDictionary(item => item.Table);
        var hasSeveralSchemas = structure.Schemas.Count(schema => schema.Tables.Count > 0 || getObjects(schema).Any()) > 1;
        _items = structure.Schemas.SelectMany(getObjects)
            .Select(source => new DependentItemAdapter
            {
                Source = source,
                Name = hasSeveralSchemas ? $"{source.SchemaName}.{source.Name}" : source.Name,
                Tables = exploration.FindTables(source)?.Select(table => items[table]).ToList()
            })
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        ShowMatchingItems();
    }

    /// <summary>Finds the same object, by schema and name, in the last analysis.</summary>
    public DependentItemAdapter? Find(DependentItemAdapter item) =>
        _items.FirstOrDefault(other => other.Source.SchemaName == item.Source.SchemaName && other.Source.Name == item.Source.Name);

    /// <summary>An object is added when all its tables are in the perspective being edited.</summary>
    public void FollowTables()
    {
        foreach (var item in _items.Where(item => item.HasTables))
        {
            item.IsAdded = item.Tables!.All(table => table.IsAdded);
            item.CanAdd = item.Tables!.Any(table => table.CanAdd);
        }
    }

    // An empty name refreshes every property.
    private void ShowMatchingItems()
    {
        var search = Search.Trim();
        MatchingItems = _items.Where(item => item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)).ToList();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
    }
}
