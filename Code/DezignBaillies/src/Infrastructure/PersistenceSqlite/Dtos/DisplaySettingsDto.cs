using DezignBaillies.Contracts.Diagrams;

namespace PersistenceSqlite.Dtos;

// Saved as JSON with its model.
public class DisplaySettingsDto
{
    public DiagramLayoutEnum Layout { get; set; }
    public bool ShowTypes { get; set; }
    public List<DiagramColumnMarkEnum> Marks { get; set; } = [];
    public DiagramColumnDisplayEnum ColumnDisplay { get; set; }
}
