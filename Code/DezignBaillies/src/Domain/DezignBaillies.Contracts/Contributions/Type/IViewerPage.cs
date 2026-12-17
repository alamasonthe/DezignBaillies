namespace DezignBaillies.Contracts.Contributions.Type;

public interface IViewerPage
{
    IContributionInfo Info { get; set; }
    InterfaceTypeEnum InterfaceType { get; set; }
    Task<object?> GetViewerAsync(object diagram);
}
