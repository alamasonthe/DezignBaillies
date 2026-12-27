namespace DezignBaillies.Contracts.Contributions;

/// <summary>Interface technology of the running application, declared once at startup.</summary>
public interface IInterfaceContext
{
    InterfaceTypeEnum InterfaceType { get; set; }
}
