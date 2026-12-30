using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Diagrams;

public class DiagramContentService : IDiagramContentService
{
    private IEntityFactory _factory;
    private IDatabaseExplorationService _exploration;
    private IObjectDependencyService _dependencies;

    public DiagramContentService(IEntityFactory factory, IDatabaseExplorationService exploration, IObjectDependencyService dependencies)
    {
        _factory = factory;
        _exploration = exploration;
        _dependencies = dependencies;
    }

    public IDictionary<ITable, string> GetTableIds(IDatabaseStructure structure) =>
        GetTables(structure).Index().ToDictionary(item => item.Item, item => $"table{item.Index + 1}");

    public IDiagramContent GetContent(IDatabaseStructure structure, IExploration? exploration, ColumnDisplayEnum columns,
        ISet<(string SchemaName, string TableName, string ColumnName)>? favorites,
        (IList<(string SchemaName, string TableName)> Tables, ISet<(string SchemaName, string TableName, string ColumnName)> FavoriteColumns)? perspective = null,
        IDependentObject? source = null)
    {
        var ids = GetTableIds(structure);
        var visible = exploration is null ? GetTables(structure).ToHashSet() : _exploration.FindVisibleTables(structure, exploration);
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
                : _exploration.FindExplorableTables(structure, exploration).Select(table => ids[table]).ToList()
        };
    }

    private static IEnumerable<ITable> GetTables(IDatabaseStructure structure) => structure.Schemas.SelectMany(schema => schema.Tables);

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

    // A foreign key toward a table that is not shown is still a key.
    private static bool IsKey(ITable table, IColumn column) => table.PrimaryKey?.Columns.Contains(column) == true
        || table.ForeignKeys.Any(key => key.ColumnPairs.Any(pair => pair.SourceColumn == column));

    // The tables are copied, because their foreign keys reference the other copies and the columns not shown are removed.
    private Dictionary<ITable, ITable> CopyTables(ISet<ITable> tables, ColumnDisplayEnum columns,
        ISet<(string SchemaName, string TableName, string ColumnName)>? favorites,
        (IList<(string SchemaName, string TableName)> Tables, ISet<(string SchemaName, string TableName, string ColumnName)> FavoriteColumns)? perspective, IDependentObject? source)
    {
        var usedTables = source is null ? [] : _dependencies.FindTables(source) ?? [];
        var usedColumns = source is null ? new Dictionary<ITable, IList<IColumn>?>() : _dependencies.FindUsedColumns(source);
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
