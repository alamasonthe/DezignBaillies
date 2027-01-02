using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Diagrams;

public class TableExplorationService : ITableExplorationService
{
    public ITableExploration Start(ITable table) => new TableExploration { StartTables = [table], ExpandedTables = [table] };

    public ITableExploration Start(IList<ITable> tables) => new TableExploration { StartTables = tables };

    public ITableExploration? Toggle(IDatabaseStructure structure, ITableExploration exploration, ITable table)
    {
        if (!FindExplorableTables(structure, exploration).Contains(table))
            return null;

        var expanded = exploration.ExpandedTables.Contains(table)
            ? exploration.ExpandedTables.Where(item => item != table)
            : exploration.ExpandedTables.Append(table);
        return Create(GetNeighbors(structure), exploration.StartTables, exploration.KeptTables, expanded);
    }

    public ITableExploration? ChangeTables(IDatabaseStructure structure, ITableExploration exploration, IList<ITable> startTables, IList<ITable> keptTables) =>
        startTables.Count + keptTables.Count > 0
            ? Create(GetNeighbors(structure), startTables, keptTables, exploration.ExpandedTables)
            : null;

    public ITableExploration? Renew(IDatabaseStructure structure, ITableExploration exploration)
    {
        var tables = GetTables(structure).ToDictionary(table => (table.SchemaName, table.Name));
        IList<ITable> Find(IList<ITable> previous) =>
            previous.Select(table => tables.GetValueOrDefault((table.SchemaName, table.Name))).OfType<ITable>().ToList();

        var renewed = new TableExploration
        {
            StartTables = Find(exploration.StartTables),
            ExpandedTables = Find(exploration.ExpandedTables)
        };
        return ChangeTables(structure, renewed, renewed.StartTables, Find(exploration.KeptTables));
    }

    public ISet<ITable> FindVisibleTables(IDatabaseStructure structure, ITableExploration exploration) =>
        FindVisibleTables(GetNeighbors(structure), exploration);

    public IList<ITable> FindExplorableTables(IDatabaseStructure structure, ITableExploration exploration)
    {
        var neighbors = GetNeighbors(structure);
        var visible = FindVisibleTables(neighbors, exploration);
        return visible.Where(table => IsExplorable(table, neighbors, visible, exploration)).ToList();
    }

    private static IEnumerable<ITable> GetTables(IDatabaseStructure structure) => structure.Tables;

    private static ILookup<ITable, ITable> GetNeighbors(IDatabaseStructure structure)
    {
        var links = GetTables(structure)
            .SelectMany(source => source.ForeignKeys, (source, key) => (Source: source, Target: key.ReferencedTable))
            .ToList();
        return links.Concat(links.Select(link => (Source: link.Target, Target: link.Source)))
            .ToLookup(link => link.Source, link => link.Target);
    }

    // An expanded table that is no longer visible is forgotten.
    private static TableExploration Create(ILookup<ITable, ITable> neighbors, IList<ITable> start, IList<ITable> kept, IEnumerable<ITable> expanded)
    {
        var exploration = new TableExploration { StartTables = start, KeptTables = kept, ExpandedTables = expanded.ToList() };
        var visible = FindVisibleTables(neighbors, exploration);
        exploration.ExpandedTables = exploration.ExpandedTables.Where(visible.Contains).ToList();
        return exploration;
    }

    private static HashSet<ITable> FindVisibleTables(ILookup<ITable, ITable> neighbors, ITableExploration exploration)
    {
        var visible = new HashSet<ITable>(exploration.StartTables);
        visible.UnionWith(exploration.KeptTables);

        // An expanded table counts only when something else makes it visible, even through other expanded tables.
        var waiting = exploration.ExpandedTables.ToList();
        while (waiting.Find(visible.Contains) is { } table)
        {
            waiting.Remove(table);
            visible.UnionWith(neighbors[table]);
        }

        return visible;
    }

    // A click has an effect when the table has a neighbor to add, or is already expanded.
    private static bool IsExplorable(ITable table, ILookup<ITable, ITable> neighbors, HashSet<ITable> visible, ITableExploration exploration) =>
        neighbors[table].Any(neighbor => neighbor != table && (exploration.ExpandedTables.Contains(table) || !visible.Contains(neighbor)));
}
