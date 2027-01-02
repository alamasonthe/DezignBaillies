using DezignBaillies.Contracts.Diagrams;


namespace DezignBaillies.Application.Diagrams;

public class DiagramOptions : IDiagramOptions
{
    public DiagramLayoutEnum Layout { get; set; } = DiagramLayoutEnum.Horizontal;
    public bool ShowTypes { get; set; } = true;
    public IList<DiagramColumnMarkEnum> Marks { get; set; } = Enum.GetValues<DiagramColumnMarkEnum>().ToList();
}
