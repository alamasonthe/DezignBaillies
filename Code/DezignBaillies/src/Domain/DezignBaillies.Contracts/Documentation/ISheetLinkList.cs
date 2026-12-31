namespace DezignBaillies.Contracts.Documentation;

/// <summary>The objects linked to an object in the same way.</summary>
public interface ISheetLinkList
{
    /// <summary>For example "Depends on".</summary>
    string Title { get; set; }

    IList<ISheetLink> Links { get; set; }
}
