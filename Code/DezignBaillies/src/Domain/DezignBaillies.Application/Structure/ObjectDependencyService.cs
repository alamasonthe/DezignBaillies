using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class ObjectDependencyService : IObjectDependencyService
{
    public IList<ITable>? FindTables(IDependentObject source)
    {
        var dependencies = FindUsedObjects(source).Select(item => item.Object.Dependencies).ToList();
        return dependencies.Contains(null) ? null : dependencies.SelectMany(item => item!.Tables).Distinct().ToList();
    }

    public IDictionary<ITable, IList<IColumn>?> FindUsedColumns(IDependentObject source)
    {
        // Each object gives its own list for a table. One list that is missing makes the whole list of this table unknown.
        var lists = FindUsedObjects(source).Select(item => item.Object.Dependencies).OfType<IDependencies>()
            .SelectMany(item => item.Tables, (item, table) => (Table: table, IsSearched: item.UsedColumns.TryGetValue(table, out var columns), Columns: columns))
            .ToLookup(item => item.Table);
        return lists.Where(table => table.All(item => item.IsSearched)).ToDictionary(table => table.Key,
            table => table.Any(item => item.Columns is null) ? null : (IList<IColumn>?)table.SelectMany(item => item.Columns!).Distinct().ToList());
    }

    public IDictionary<ITable, IList<ITableUser>> FindUsers(IDatabaseStructure structure)
    {
        var users = new Dictionary<ITable, IList<ITableUser>>();
        foreach (var source in GetDependentObjects(structure))
        {
            var found = new HashSet<ITable>();
            foreach (var (used, through) in FindUsedObjects(source))
            {
                foreach (var table in (used.Dependencies?.Tables ?? []).Where(found.Add))
                {
                    if (!users.ContainsKey(table))
                        users.Add(table, []);
                    users[table].Add(new TableUser { Source = source, Through = through });
                }
            }
        }

        return users;
    }

    private static IEnumerable<IDependentObject> GetDependentObjects(IDatabaseStructure structure) =>
        structure.Views.Concat<IDependentObject>(structure.StoredProcedures).Concat(structure.Functions);

    // Gives the source, then the objects that it uses, the nearest ones first, with the object used by the source to reach them.
    // Each object is read once, so objects that call each other do not block.
    private static IEnumerable<(IDependentObject Object, IDependentObject? Through)> FindUsedObjects(IDependentObject source)
    {
        var objects = new HashSet<IDependentObject> { source };
        var waiting = new Queue<(IDependentObject Object, IDependentObject? Through)>([(source, null)]);
        while (waiting.TryDequeue(out var current))
        {
            yield return current;
            if (current.Object.Dependencies is not { } dependencies)
                continue;

            var usedObjects = dependencies.Views.Concat<IDependentObject>(dependencies.StoredProcedures).Concat(dependencies.Functions);
            foreach (var used in usedObjects.Where(objects.Add))
                waiting.Enqueue((used, current.Through ?? used));
        }
    }
}
