using DezignBaillies.Contracts.Documentation;

namespace DezignBaillies.Application.Documentation;

public class SheetLinkList : ISheetLinkList
{
    public required string Title { get; set; }
    public IList<ISheetLink> Links { get; set; } = [];
}
