using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Diagrams;

/// <summary>
/// Optional abilities of a viewer returned by <see cref="IDiagramVisualization"/>.
/// The user explores the database by clicking the tables of the diagram.
/// </summary>
public interface IExplorableViewer
{
    /// <summary>Ids, written by the generator, of the tables that react to a click. The user can recognize them.</summary>
    IList<string> ClickableTables { get; set; }

    /// <summary>Gives the id of a table of <see cref="ClickableTables"/>.</summary>
    event Action<string>? TableClicked;

    /// <summary>
    /// Ids of the tables that the user chose while composing a list, or null when no list is being composed.
    /// These tables are outlined, never in the diagram itself. During this time, each table of the diagram can be dragged.
    /// </summary>
    IList<string>? SelectedTables { get; set; }

    /// <summary>Gives the id of a table that the user starts to drag. The application continues the drag and drop.</summary>
    event Action<string>? TableDragged;

    /// <summary>
    /// Replaces the diagram without changing the zoom. The given table stays at the same place of the screen.
    /// When it is new or removed, a table at the center stays instead, and the view moves only if a new table would be hidden.
    /// The tables that were not in the previous diagram are highlighted for a moment.
    /// </summary>
    void Show(string diagram, string tableId);
}
