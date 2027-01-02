using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Diagrams;

public class TableExploration : ITableExploration
{
    public required IList<ITable> StartTables { get; set; }
    public IList<ITable> KeptTables { get; set; } = [];
    public IList<ITable> ExpandedTables { get; set; } = [];
}
