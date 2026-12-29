namespace DezignBaillies.Contracts.Contributions;

/// <summary>
/// Optional ability of a viewer returned by <see cref="IDiagramVisualization"/>.
/// The user marks their favorite columns in the diagram. The marks belong to the viewer, never to the diagram itself.
/// </summary>
public interface IFavoriteViewer
{
    /// <summary>
    /// Ids, written by the generator, of the columns that have a mark, and whether each one is a favorite.
    /// Without mark to show, it is null. An unknown id is ignored.
    /// </summary>
    IDictionary<string, bool>? FavoriteColumns { get; set; }

    /// <summary>Gives the id of a column of <see cref="FavoriteColumns"/> whose mark is clicked. The application changes the mark.</summary>
    event Action<string>? FavoriteClicked;
}
