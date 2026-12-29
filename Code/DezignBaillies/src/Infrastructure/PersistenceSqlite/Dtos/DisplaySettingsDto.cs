using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;

namespace PersistenceSqlite.Dtos;

// Saved as JSON with its model.
public class DisplaySettingsDto
{
    public DiagramLayoutEnum Layout { get; set; }
    public bool ShowTypes { get; set; }
    public List<ColumnMarkEnum> Marks { get; set; } = [];
    public ColumnDisplayEnum ColumnDisplay { get; set; }
}
