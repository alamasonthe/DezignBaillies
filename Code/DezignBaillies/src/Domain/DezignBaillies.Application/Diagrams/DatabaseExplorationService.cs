using System.Globalization;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Diagrams;

public class DatabaseExplorationService : IDatabaseExplorationService
{
    private static string FullDiagramTableLimitKey { get; set; } = "FullDiagramTableLimit";
    private static string ColumnDisplayKey { get; set; } = "ColumnDisplay";
    private static int DefaultFullDiagramTableLimit { get; set; } = 50;

    private IDatabaseRepository _repository;
    private IEntityFactory _factory;
    private ISettingsStorage _settings;

    public DatabaseExplorationService(IDatabaseRepository repository, IEntityFactory factory, ISettingsStorage settings)
    {
        _repository = repository;
        _factory = factory;
        _settings = settings;
    }

    public async Task<bool> IsLargeAsync(IDatabaseStructure structure)
    {
        var limit = await GetNumberAsync(FullDiagramTableLimitKey) ?? DefaultFullDiagramTableLimit;
        return structure.Schemas.Sum(schema => schema.Tables.Count) > limit;
    }

    public async Task<ColumnDisplayEnum> GetDefaultColumnDisplayAsync() =>
        Enum.TryParse<ColumnDisplayEnum>(await _settings.GetSetting(ColumnDisplayKey), out var columns) && Enum.IsDefined(columns)
            ? columns
            : ColumnDisplayEnum.All;

    public async Task<IDatabaseStructure> LoadStructureAsync(IDatabase database)
    {
        // The persistence may work synchronously, so the reading runs in the background.
        var structure = database.Id is { } id ? await Task.Run(() => _repository.GetStructureAsync(id)) : null;
        return structure ?? throw new InvalidOperationException("The database has not been analyzed.");
    }

    public IExploration Start(ITable table) => new Exploration { StartTables = [table], ExpandedTables = [table] };

    public IExploration Start(IList<ITable> tables) => new Exploration { StartTables = tables };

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
        foreach (var source in structure.Schemas.SelectMany(GetDependentObjects))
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

    private static IEnumerable<IDependentObject> GetDependentObjects(ISchema schema) =>
        schema.Views.Concat<IDependentObject>(schema.StoredProcedures).Concat(schema.Functions);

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

    public IDictionary<ITable, string> GetTableIds(IDatabaseStructure structure) =>
        GetTables(structure).Index().ToDictionary(item => item.Item, item => $"table{item.Index + 1}");

    public IExploration? Toggle(IDatabaseStructure structure, IExploration exploration, string tableId)
    {
        var neighbors = GetNeighbors(structure);
        var visible = FindVisibleTables(neighbors, exploration);
        var table = GetTableIds(structure).FirstOrDefault(item => item.Value == tableId).Key;
        if (table is null || !visible.Contains(table) || !IsExplorable(table, neighbors, visible, exploration))
            return null;

        var expanded = exploration.ExpandedTables.Contains(table)
            ? exploration.ExpandedTables.Where(item => item != table)
            : exploration.ExpandedTables.Append(table);
        return Create(neighbors, exploration.StartTables, exploration.KeptTables, expanded);
    }

    public IExploration? ChangeTables(IDatabaseStructure structure, IExploration exploration, IList<ITable> startTables, IList<ITable> keptTables) =>
        startTables.Count + keptTables.Count > 0
            ? Create(GetNeighbors(structure), startTables, keptTables, exploration.ExpandedTables)
            : null;

    public IExploration? Renew(IDatabaseStructure structure, IExploration exploration)
    {
        var tables = GetTables(structure).ToDictionary(table => (table.SchemaName, table.Name));
        IList<ITable> Find(IList<ITable> previous) =>
            previous.Select(table => tables.GetValueOrDefault((table.SchemaName, table.Name))).OfType<ITable>().ToList();

        var renewed = new Exploration
        {
            StartTables = Find(exploration.StartTables),
            ExpandedTables = Find(exploration.ExpandedTables)
        };
        return ChangeTables(structure, renewed, renewed.StartTables, Find(exploration.KeptTables));
    }

    public IDiagramContent GetContent(IDatabaseStructure structure, IExploration? exploration, ColumnDisplayEnum columns,
        ISet<(string SchemaName, string TableName, string ColumnName)>? favorites,
        (IList<(string SchemaName, string TableName)> Tables, ISet<(string SchemaName, string TableName, string ColumnName)> FavoriteColumns)? perspective = null,
        IDependentObject? source = null)
    {
        var ids = GetTableIds(structure);
        var neighbors = GetNeighbors(structure);
        var visible = exploration is null ? GetTables(structure).ToHashSet() : FindVisibleTables(neighbors, exploration);
        var isComplete = exploration is null && columns == ColumnDisplayEnum.All;
        var copies = isComplete
            ? visible.ToDictionary(table => table)
            : CopyTables(visible, columns, favorites, perspective, source);
        var columnIds = visible.SelectMany(table => table.Columns.Index(), (table, item) => (item.Item, Id: $"{ids[table]}.{item.Index + 1}"))
            .ToDictionary(item => item.Item, item => item.Id);
        return new DiagramContent
        {
            Structure = isComplete ? structure : CreateSubset(structure, copies),
            TableIds = copies.ToDictionary(item => item.Value, item => ids[item.Key]),
            ColumnIds = columnIds,
            ColumnMarks = columns is ColumnDisplayEnum.Keys or ColumnDisplayEnum.None
                ? new Dictionary<ColumnMarkEnum, IDictionary<string, bool>>()
                : GetMarks(copies, columnIds, favorites, perspective),
            ExplorableTables = exploration is null
                ? []
                : visible.Where(table => IsExplorable(table, neighbors, visible, exploration)).Select(table => ids[table]).ToList()
        };
    }

    private static Dictionary<ColumnMarkEnum, IDictionary<string, bool>> GetMarks(Dictionary<ITable, ITable> copies, Dictionary<IColumn, string> columnIds,
        ISet<(string SchemaName, string TableName, string ColumnName)>? favorites,
        (IList<(string SchemaName, string TableName)> Tables, ISet<(string SchemaName, string TableName, string ColumnName)> FavoriteColumns)? perspective)
    {
        var marks = new Dictionary<ColumnMarkEnum, IDictionary<string, bool>>();
        void Add(ColumnMarkEnum mark, IEnumerable<KeyValuePair<ITable, ITable>> tables, ISet<(string SchemaName, string TableName, string ColumnName)> marked)
        {
            var columns = tables.SelectMany(item => item.Value.Columns.Where(column => !IsKey(item.Key, column)),
                    (item, column) => (Id: columnIds[column], IsMarked: marked.Contains(GetName(item.Key, column))))
                .ToDictionary(item => item.Id, item => item.IsMarked);
            if (columns.Count > 0)
                marks.Add(mark, columns);
        }

        if (favorites is not null)
            Add(ColumnMarkEnum.Favorite, copies, favorites);
        if (perspective is { } present)
            Add(ColumnMarkEnum.PerspectiveFavorite, copies.Where(item => present.Tables.Contains((item.Key.SchemaName, item.Key.Name))), present.FavoriteColumns);
        return marks;
    }

    private static (string SchemaName, string TableName, string ColumnName) GetName(ITable table, IColumn column) => (table.SchemaName, table.Name, column.Name);

    private async Task<int?> GetNumberAsync(string key)
    {
        var value = await _settings.GetSetting(key);
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    private static IEnumerable<ITable> GetTables(IDatabaseStructure structure) => structure.Schemas.SelectMany(schema => schema.Tables);

    private static ILookup<ITable, ITable> GetNeighbors(IDatabaseStructure structure)
    {
        var links = GetTables(structure)
            .SelectMany(source => source.ForeignKeys, (source, key) => (Source: source, Target: key.ReferencedTable))
            .ToList();
        return links.Concat(links.Select(link => (Source: link.Target, Target: link.Source)))
            .ToLookup(link => link.Source, link => link.Target);
    }

    // An expanded table that is no longer visible is forgotten.
    private static Exploration Create(ILookup<ITable, ITable> neighbors, IList<ITable> start, IList<ITable> kept, IEnumerable<ITable> expanded)
    {
        var exploration = new Exploration { StartTables = start, KeptTables = kept, ExpandedTables = expanded.ToList() };
        var visible = FindVisibleTables(neighbors, exploration);
        exploration.ExpandedTables = exploration.ExpandedTables.Where(visible.Contains).ToList();
        return exploration;
    }

    private static HashSet<ITable> FindVisibleTables(ILookup<ITable, ITable> neighbors, IExploration exploration)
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
    private static bool IsExplorable(ITable table, ILookup<ITable, ITable> neighbors, HashSet<ITable> visible, IExploration exploration) =>
        neighbors[table].Any(neighbor => neighbor != table && (exploration.ExpandedTables.Contains(table) || !visible.Contains(neighbor)));

    // A foreign key toward a table that is not shown is still a key.
    private static bool IsKey(ITable table, IColumn column) => table.PrimaryKey?.Columns.Contains(column) == true
        || table.ForeignKeys.Any(key => key.ColumnPairs.Any(pair => pair.SourceColumn == column));

    // The tables are copied, because their foreign keys reference the other copies and the columns not shown are removed.
    private Dictionary<ITable, ITable> CopyTables(HashSet<ITable> tables, ColumnDisplayEnum columns,
        ISet<(string SchemaName, string TableName, string ColumnName)>? favorites,
        (IList<(string SchemaName, string TableName)> Tables, ISet<(string SchemaName, string TableName, string ColumnName)> FavoriteColumns)? perspective, IDependentObject? source)
    {
        var usedTables = source is null ? [] : FindTables(source) ?? [];
        var usedColumns = source is null ? new Dictionary<ITable, IList<IColumn>?>() : FindUsedColumns(source);
        // A column in use must never be hidden, so a table without a complete list shows all its columns.
        bool IsUsed(ITable table, IColumn column) =>
            usedTables.Contains(table) && (!usedColumns.TryGetValue(table, out var list) || list is null || list.Contains(column));

        // A foreign key can reference a unique column that belongs to no key.
        var linkedColumns = tables.SelectMany(table => table.ForeignKeys)
            .SelectMany(key => key.ColumnPairs, (_, pair) => pair.ReferencedColumn).ToHashSet();
        bool IsPerspectiveFavorite(ITable table, IColumn column) => perspective is { } present
            && present.FavoriteColumns.Contains(GetName(table, column)) && present.Tables.Contains((table.SchemaName, table.Name));
        bool IsShown(ITable table, IColumn column) => columns switch
        {
            ColumnDisplayEnum.None => false,
            ColumnDisplayEnum.Keys => linkedColumns.Contains(column) || IsKey(table, column),
            ColumnDisplayEnum.KeysAndFavorites => linkedColumns.Contains(column) || IsKey(table, column) || favorites?.Contains(GetName(table, column)) == true,
            ColumnDisplayEnum.KeysAndAllFavorites => linkedColumns.Contains(column) || IsKey(table, column)
                || favorites?.Contains(GetName(table, column)) == true || IsPerspectiveFavorite(table, column),
            ColumnDisplayEnum.KeysAndUsedColumns => linkedColumns.Contains(column) || IsKey(table, column) || IsUsed(table, column),
            _ => true
        };
        var copies = tables.ToDictionary(table => table, table => _factory.CreateTable(table.SchemaName, table.Name,
            table.Columns.Where(column => IsShown(table, column)).ToList(), table.PrimaryKey, []));
        foreach (var (table, copy) in copies)
        {
            foreach (var key in table.ForeignKeys)
                copy.ForeignKeys.Add(_factory.CreateForeignKey(key.Name, copies.GetValueOrDefault(key.ReferencedTable, key.ReferencedTable), key.ColumnPairs));
        }

        return copies;
    }

    private IDatabaseStructure CreateSubset(IDatabaseStructure structure, Dictionary<ITable, ITable> copies)
    {
        return _factory.CreateDatabaseStructure(structure.Schemas
            .Select(schema => _factory.CreateSchema(schema.Id, schema.Name,
                schema.Tables.Where(copies.ContainsKey).Select(table => copies[table]).ToList(), [], [], []))
            .Where(schema => schema.Tables.Count > 0)
            .ToList());
    }
}
