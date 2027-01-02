using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Diagrams;

/// <summary>
/// Optional ability of a viewer returned by <see cref="IDiagramVisualization"/>.
/// The user marks columns in the diagram. The marks belong to the viewer, never to the diagram itself.
/// </summary>
public interface IMarkableViewer
{
    /// <summary>
    /// For each kind of mark to show, the ids, written by the generator, of the columns that have it, and whether each column is marked.
    /// The kinds are placed from the end of the rows, in this order. An unknown id is ignored.
    /// </summary>
    IDictionary<DiagramColumnMarkEnum, IDictionary<string, bool>> ColumnMarks { get; set; }

    /// <summary>Gives the kind and the column id of a mark that is clicked. The application changes the mark.</summary>
    event Action<DiagramColumnMarkEnum, string>? MarkClicked;
}
