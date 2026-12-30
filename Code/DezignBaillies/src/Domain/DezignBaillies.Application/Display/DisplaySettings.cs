using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;

namespace DezignBaillies.Application.Display;

public class DisplaySettings : IDisplaySettings
{
    public DiagramLayoutEnum Layout { get; set; }
    public bool ShowTypes { get; set; }
    public IList<ColumnMarkEnum> Marks { get; set; } = [];
    public ColumnDisplayEnum ColumnDisplay { get; set; }
}
