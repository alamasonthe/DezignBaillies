using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Diagrams;

public class DiagramContent : IDiagramContent
{
    public required IDatabaseStructure Structure { get; set; }
    public IDictionary<ITable, string> TableIds { get; set; } = new Dictionary<ITable, string>();
    public IDictionary<IColumn, string> ColumnIds { get; set; } = new Dictionary<IColumn, string>();
    public IDictionary<DiagramColumnMarkEnum, IDictionary<string, bool>> ColumnMarks { get; set; } = new Dictionary<DiagramColumnMarkEnum, IDictionary<string, bool>>();
    public IList<string> ExplorableTables { get; set; } = [];
}
