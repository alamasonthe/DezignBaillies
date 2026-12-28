using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class DiagramContent : IDiagramContent
{
    public required IDatabaseStructure Structure { get; set; }
    public IDictionary<ITable, string> TableIds { get; set; } = new Dictionary<ITable, string>();
    public IList<string> ExplorableTables { get; set; } = [];
}
