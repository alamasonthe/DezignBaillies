using System.ComponentModel;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

/// <summary>The views of an opened database. The user chooses one to see its tables.</summary>
public sealed class ViewsAdapter(IDatabaseExplorationService exploration) : INotifyPropertyChanged
{
    private IList<ViewItemAdapter> _items = [];
    private string _search = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Whether the last analysis found views.</summary>
    public bool HasViews => _items.Count > 0;

    public string Search
    {
        get => _search;
        set
        {
            _search = value;
            ShowMatchingItems();
        }
    }

    public IList<ViewItemAdapter> MatchingItems { get; set; } = [];

    public bool HasNoMatch => HasViews && MatchingItems.Count == 0;

    /// <summary>Why some views cannot be shown, or null when the tables of all views are known.</summary>
    public string? Notice
    {
        get
        {
            var unknown = _items.Where(item => item.Tables is null).ToList();
            if (unknown.Count == 0)
                return null;

            // Only an analysis older than this feature gives no reason.
            return unknown.Any(item => item.View.DependenciesError is null)
                ? "The tables used by some views are not known. Select Analyze to read them."
                : "The tables used by some views cannot be read. Point to a view to see the reason.";
        }
    }

    /// <summary>Each analysis creates new views and new tables.</summary>
    public void Renew(IDatabaseStructure structure, IList<TableItemAdapter> tables)
    {
        var items = tables.ToDictionary(item => item.Table);
        var hasSeveralSchemas = structure.Schemas.Count(schema => schema.Tables.Count + schema.Views.Count > 0) > 1;
        _items = structure.Schemas.SelectMany(schema => schema.Views)
            .Select(view => new ViewItemAdapter
            {
                View = view,
                Name = hasSeveralSchemas ? $"{view.SchemaName}.{view.Name}" : view.Name,
                Tables = exploration.FindTables(view)?.Select(table => items[table]).ToList()
            })
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        ShowMatchingItems();
    }

    /// <summary>Finds the same view, by schema and name, in the last analysis.</summary>
    public ViewItemAdapter? Find(ViewItemAdapter item) =>
        _items.FirstOrDefault(other => other.View.SchemaName == item.View.SchemaName && other.View.Name == item.View.Name);

    /// <summary>A view is added when all its tables are in the perspective being edited.</summary>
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
