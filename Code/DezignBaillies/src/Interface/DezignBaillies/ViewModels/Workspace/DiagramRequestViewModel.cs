using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.ViewModels.Workspace;

/// <summary>Everything that decides what a diagram contains and how it looks, at the moment when it is requested.</summary>
public class DiagramRequestViewModel
{
    public required IDatabaseStructure Structure { get; set; }

    /// <summary>The chosen table, view, procedure, function or perspective, or null.</summary>
    public ListItemViewModel? Item { get; set; }

    /// <summary>The explored tables, or null for the entire database.</summary>
    public IExploration? Exploration { get; set; }

    public required IDiagramOptions Options { get; set; }

    /// <summary>The choice of the user, even when the content cannot follow it.</summary>
    public required ColumnDisplayViewModel ColumnDisplay { get; set; }

    public required IDiagramContent Content { get; set; }
}
