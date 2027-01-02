using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class TableUsage : ITableUsage
{
    public required IDependentObject Source { get; set; }
    public IDependentObject? Through { get; set; }
}
