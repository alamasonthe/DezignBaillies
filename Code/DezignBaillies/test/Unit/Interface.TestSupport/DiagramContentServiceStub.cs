using DezignBaillies.Application;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;

namespace TestSupport;

public class DiagramContentServiceStub : IDiagramContentService
{
    public IDatabaseStructure Neighborhood { get; set; } = new DatabaseStructure();
    public IList<string> Explored { get; set; } = [];
    public IList<string> Visible { get; set; } = [];
    public IList<DiagramColumnDisplayEnum> RequestedColumns { get; set; } = [];

    private DiagramContentService Rules { get; set; } = new(new EntityFactory(), new TableExplorationService(), new ObjectDependencyService());

    public IDictionary<ITable, string> GetTableIds(IDatabaseStructure structure) => Rules.GetTableIds(structure);

    public IDiagramContent GetContent(IDatabaseStructure structure, ITableExploration? exploration, DiagramColumnDisplayEnum columns,
        ISet<(string? SchemaName, string TableName, string ColumnName)>? favorites,
        (IList<(string? SchemaName, string TableName)> Tables, ISet<(string? SchemaName, string TableName, string ColumnName)> FavoriteColumns)? perspective,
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
