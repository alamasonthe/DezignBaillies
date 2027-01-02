using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>The views, the stored procedures or the functions of an opened database. The user chooses one to see its tables.</summary>
public sealed class DependentListViewModel(
    string kind, Func<IDatabaseStructure, IEnumerable<IDependentObject>> getObjects, IObjectDependencyService dependencies)
{
    /// <summary>All the objects, whatever the search.</summary>
    public IList<DependentItemViewModel> Items { get; set; } = [];

    /// <summary>Whether the last analysis found some of these objects.</summary>
    public bool HasItems => Items.Count > 0;

    /// <summary>Title of these objects among others.</summary>
    public string Title => $"{char.ToUpperInvariant(kind[0])}{kind[1..]}s";

    /// <summary>Why some objects cannot be shown, or null when the tables of all of them are known.</summary>
    public string? Notice
    {
        get
        {
            var unknown = Items.Where(item => item.Tables is null).ToList();
            if (unknown.Count == 0)
                return null;

            // Only an analysis older than this feature gives no reason.
            return unknown.Any(item => item.Source.DependenciesError is null)
                ? $"The tables used by some {kind}s are not known. Select Structure to read them."
                : $"The tables used by some {kind}s cannot be read. Point to a {kind} to see the reason.";
        }
    }

    /// <summary>Each analysis creates new objects and new tables.</summary>
    public void Renew(IDatabaseStructure structure, IList<TableItemViewModel> tables) =>
        Items = DependentObjectAdapter.CreateItems(structure, getObjects, dependencies.FindTables, tables);

    /// <summary>Finds the same object, by schema and name, in the last analysis.</summary>
    public DependentItemViewModel? Find(DependentItemViewModel item) =>
        Items.FirstOrDefault(other => other.Source.SchemaName == item.Source.SchemaName && other.Source.Name == item.Source.Name);

    /// <summary>An object is added when all its tables are in the perspective being edited.</summary>
    public void FollowTables()
    {
        foreach (var item in Items.Where(item => item.HasTables))
        {
            item.IsAdded = item.Tables!.All(table => table.IsAdded);
            item.CanAdd = item.Tables!.Any(table => table.CanAdd);
        }
    }
}
