using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Diagrams;

public class Exploration : IExploration
{
    public required IList<ITable> StartTables { get; set; }
    public IList<ITable> KeptTables { get; set; } = [];
    public IList<ITable> ExpandedTables { get; set; } = [];
}
