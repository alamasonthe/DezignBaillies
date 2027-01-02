using DezignBaillies.Contracts.Diagrams;

namespace DezignBaillies.Contracts.Display;

/// <summary>How the user wants to see the diagrams of a database.</summary>
public interface IDisplaySettings
{
    DiagramLayoutEnum Layout { get; set; }
    bool ShowTypes { get; set; }

    /// <summary>The marks that the user sees and changes in the diagram.</summary>
    IList<DiagramColumnMarkEnum> Marks { get; set; }
    DiagramColumnDisplayEnum ColumnDisplay { get; set; }
}
