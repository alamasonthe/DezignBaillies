using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Diagrams;

public class TableUser : ITableUser
{
    public required IDependentObject Source { get; set; }
    public IDependentObject? Through { get; set; }
}
