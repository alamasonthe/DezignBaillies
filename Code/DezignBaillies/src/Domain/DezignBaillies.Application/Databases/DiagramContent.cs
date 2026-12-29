using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class DiagramContent : IDiagramContent
{
    public required IDatabaseStructure Structure { get; set; }
    public IDictionary<ITable, string> TableIds { get; set; } = new Dictionary<ITable, string>();
    public IDictionary<IColumn, string> ColumnIds { get; set; } = new Dictionary<IColumn, string>();
    public IDictionary<ColumnMarkEnum, IDictionary<string, bool>> ColumnMarks { get; set; } = new Dictionary<ColumnMarkEnum, IDictionary<string, bool>>();
    public IList<string> ExplorableTables { get; set; } = [];
}
