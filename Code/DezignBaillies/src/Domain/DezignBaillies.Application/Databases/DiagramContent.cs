using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class DiagramContent : IDiagramContent
{
    public required IDatabaseStructure Structure { get; set; }
    public IDictionary<ITable, string> TableIds { get; set; } = new Dictionary<ITable, string>();
    public IDictionary<IColumn, string> ColumnIds { get; set; } = new Dictionary<IColumn, string>();
    public IDictionary<string, bool> FavoriteColumns { get; set; } = new Dictionary<string, bool>();
    public IList<string> ExplorableTables { get; set; } = [];
}
