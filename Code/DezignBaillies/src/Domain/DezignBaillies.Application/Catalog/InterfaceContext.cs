using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Application.Catalog;

public class InterfaceContext : IInterfaceContext
{
    public InterfaceTypeEnum InterfaceType { get; set; }
}
