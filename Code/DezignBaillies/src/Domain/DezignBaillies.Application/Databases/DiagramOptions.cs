using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Application.Databases;

public class DiagramOptions : IDiagramOptions
{
    public DiagramLayoutEnum Layout { get; set; } = DiagramLayoutEnum.Horizontal;
    public bool ShowTypes { get; set; } = true;
    public bool ShowFavorites { get; set; } = true;
}
