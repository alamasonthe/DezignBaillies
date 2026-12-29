using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class DisplaySettings : IDisplaySettings
{
    public DiagramLayoutEnum Layout { get; set; }
    public bool ShowTypes { get; set; }
    public IList<ColumnMarkEnum> Marks { get; set; } = [];
    public ColumnDisplayEnum ColumnDisplay { get; set; }
}
