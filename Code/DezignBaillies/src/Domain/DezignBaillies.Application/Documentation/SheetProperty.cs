using DezignBaillies.Contracts.Documentation;

namespace DezignBaillies.Application.Documentation;

public class SheetProperty : ISheetProperty
{
    public required string Name { get; set; }
    public string Value { get; set; } = "";
}
