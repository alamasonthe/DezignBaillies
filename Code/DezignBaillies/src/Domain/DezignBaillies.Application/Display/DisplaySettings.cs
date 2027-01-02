using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;

namespace DezignBaillies.Application.Display;

public class DisplaySettings : IDisplaySettings
{
    public DiagramLayoutEnum Layout { get; set; }
    public bool ShowTypes { get; set; }
    public IList<DiagramColumnMarkEnum> Marks { get; set; } = [];
    public DiagramColumnDisplayEnum ColumnDisplay { get; set; }
}
