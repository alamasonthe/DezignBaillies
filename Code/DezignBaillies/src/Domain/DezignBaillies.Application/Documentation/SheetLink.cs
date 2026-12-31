using DezignBaillies.Contracts.Documentation;

namespace DezignBaillies.Application.Documentation;

public class SheetLink : ISheetLink
{
    public required IObjectSheet Target { get; set; }
    public string Explanation { get; set; } = "";
}
