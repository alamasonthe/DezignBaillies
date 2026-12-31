using DezignBaillies.Contracts.Documentation;

namespace DezignBaillies.Application.Documentation;

public class ObjectSheet : IObjectSheet
{
    public required string Name { get; set; }
    public required string Kind { get; set; }
    public string FieldTitle { get; set; } = "Field";
    public IList<ISheetField> Fields { get; set; } = [];
    public bool HasRules { get; set; }
    public string FieldCountText { get; set; } = "";
    public IList<ISheetProperty> Properties { get; set; } = [];
    public IList<string> Notices { get; set; } = [];
    public IList<ISheetLinkList> LinkLists { get; set; } = [];
    public IList<ISheetDetail> TechnicalDetails { get; set; } = [];
    public string TechnicalDetailsText { get; set; } = "";
    public string SqlText { get; set; } = "";
}
