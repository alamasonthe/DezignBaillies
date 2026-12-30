using DezignBaillies.Application;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Structure;

namespace TestSupport;

public class DatabaseExplorationServiceStub : IDatabaseExplorationService
{
    public IDatabaseStructure Neighborhood { get; set; } = new DatabaseStructure();
    public IList<string> Explored { get; set; } = [];
    public bool IsLarge { get; set; }
    public IList<string> Visible { get; set; } = [];

    public Task<bool> IsLargeAsync(IDatabaseStructure structure) => Task.FromResult(IsLarge);

    public ColumnDisplayEnum DefaultColumns { get; set; }
    public IList<ColumnDisplayEnum> RequestedColumns { get; set; } = [];

    public Task<ColumnDisplayEnum> GetDefaultColumnDisplayAsync() => Task.FromResult(DefaultColumns);

    private DatabaseExplorationService Rules { get; set; } = new(new EntityFactory(), null!);

    public IExploration Start(ITable table) => Rules.Start(table);

    public IExploration Start(IList<ITable> tables) => Rules.Start(tables);

    public IList<ITable>? FindTables(IDependentObject source) => Rules.FindTables(source);

    public IDictionary<ITable, IList<IColumn>?> FindUsedColumns(IDependentObject source) => Rules.FindUsedColumns(source);

    public IDictionary<ITable, IList<ITableUser>> FindUsers(IDatabaseStructure structure) => Rules.FindUsers(structure);

    public IDictionary<ITable, string> GetTableIds(IDatabaseStructure structure) => Rules.GetTableIds(structure);

    public IExploration? Toggle(IDatabaseStructure structure, IExploration exploration, string tableId) =>
        Rules.Toggle(structure, exploration, tableId);

    public IExploration? ChangeTables(IDatabaseStructure structure, IExploration exploration, IList<ITable> startTables, IList<ITable> keptTables) =>
        Rules.ChangeTables(structure, exploration, startTables, keptTables);

    public IExploration? Renew(IDatabaseStructure structure, IExploration exploration) => Rules.Renew(structure, exploration);

    public IDiagramContent GetContent(IDatabaseStructure structure, IExploration? exploration, ColumnDisplayEnum columns,
        ISet<(string SchemaName, string TableName, string ColumnName)>? favorites,
        (IList<(string SchemaName, string TableName)> Tables, ISet<(string SchemaName, string TableName, string ColumnName)> FavoriteColumns)? perspective,
        IDependentObject? source)
    {
        RequestedColumns.Add(columns);
        if (exploration is null)
            return Rules.GetContent(structure, exploration, columns, favorites, perspective, source);

        Explored.Add(string.Join(' ', exploration.StartTables.Select(table => table.Name)));
        var content = Rules.GetContent(structure, exploration, columns, favorites, perspective, source);
        Visible = content.TableIds.Keys.Select(table => table.Name).Order().ToList();
        content.Structure = Neighborhood;
        return content;
    }
}
