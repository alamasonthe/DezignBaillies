namespace DezignBaillies.Contracts.Contributions;

public interface IContributionInfo
{
    string Label { get; set; }
    string Description { get; set; }
    string InterfaceType { get; set; }
    /// <summary>Defaults to the module assembly when omitted.</summary>
    string? Assembly { get; set; }
    string ClassName { get; set; }
    bool Active { get; set; }
}
