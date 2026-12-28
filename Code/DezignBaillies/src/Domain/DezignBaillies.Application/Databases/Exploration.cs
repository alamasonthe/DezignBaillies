using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class Exploration : IExploration
{
    public required ITable StartTable { get; set; }
    public int Levels { get; set; }
    public IList<ITable> ExpandedTables { get; set; } = [];
}
