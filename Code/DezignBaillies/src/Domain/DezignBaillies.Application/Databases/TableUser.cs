using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class TableUser : ITableUser
{
    public required IDependentObject Source { get; set; }
    public IDependentObject? Through { get; set; }
}
