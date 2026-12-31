using DezignBaillies.Contracts.Documentation;

namespace DezignBaillies.Application.Documentation;

public class SheetDetail : ISheetDetail
{
    public required string Kind { get; set; }
    public string Name { get; set; } = "";
    public string Explanation { get; set; } = "";
}
