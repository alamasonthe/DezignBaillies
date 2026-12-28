using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class Exploration : IExploration
{
    public required IList<ITable> StartTables { get; set; }
    public int Levels { get; set; }
    public IList<ITable> KeptTables { get; set; } = [];
    public IList<ITable> ExpandedTables { get; set; } = [];
}
