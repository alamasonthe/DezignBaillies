namespace DezignBaillies.Contracts.Contributions;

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
    /// Replaces the diagram without changing the zoom. The given table stays at the same place of the screen,
    /// and the tables that were not in the previous diagram are highlighted for a moment.
    /// </summary>
    void Show(string diagram, string tableId);
}
