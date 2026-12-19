namespace DezignBaillies.Contracts.Contributions.Type;

public interface IViewerPage
{
    InterfaceTypeEnum InterfaceType { get; set; }
    Task<object?> GetViewerAsync(object diagram);
}
