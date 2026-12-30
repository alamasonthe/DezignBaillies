using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Application.Diagrams;

public class DiagramOptions : IDiagramOptions
{
    public DiagramLayoutEnum Layout { get; set; } = DiagramLayoutEnum.Horizontal;
    public bool ShowTypes { get; set; } = true;
    public IList<ColumnMarkEnum> Marks { get; set; } = Enum.GetValues<ColumnMarkEnum>().ToList();
}
