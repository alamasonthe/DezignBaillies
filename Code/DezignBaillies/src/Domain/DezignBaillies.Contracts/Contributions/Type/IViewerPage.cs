namespace DezignBaillies.Contracts.Contributions.Type;

public interface IViewerPage : IContribution
{
    InterfaceTypeEnum InterfaceType { get; set; }
    Task<object?> GetViewerAsync(object diagram);
}
