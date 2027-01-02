using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Documentation;

public class DatabaseDocumentation : IDatabaseDocumentation
{
    public required string DatabaseName { get; set; }
    public string? DatabaseManagementSystem { get; set; }
    public DateTimeOffset? AnalyzedAt { get; set; }
    public required IDatabaseStructure Structure { get; set; }
    public bool HasSeveralSchemas { get; set; }
    public IDictionary<ITable, IList<(ITable Source, IForeignKey ForeignKey)>> References { get; set; } = new Dictionary<ITable, IList<(ITable Source, IForeignKey ForeignKey)>>();
    public IDictionary<ITable, IList<ITableUsage>> TableUsages { get; set; } = new Dictionary<ITable, IList<ITableUsage>>();
    public ISet<IColumn> UniqueColumns { get; set; } = new HashSet<IColumn>();
    public IList<IDependentObject> ObjectsWithUnknownTables { get; set; } = [];
}
