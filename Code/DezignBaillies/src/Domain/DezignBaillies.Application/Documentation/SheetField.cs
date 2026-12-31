using DezignBaillies.Contracts.Documentation;

namespace DezignBaillies.Application.Documentation;

public class SheetField : ISheetField
{
    public required string Name { get; set; }
    public required string DataType { get; set; }
    public string Rules { get; set; } = "";
    public bool IsKey { get; set; }
}
