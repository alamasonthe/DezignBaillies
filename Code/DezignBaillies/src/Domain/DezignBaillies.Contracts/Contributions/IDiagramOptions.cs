namespace DezignBaillies.Contracts.Contributions;

/// <summary>Choices of the user that apply to any diagram format. A generator ignores the ones it cannot respect.</summary>
public interface IDiagramOptions
{
    DiagramLayoutEnum Layout { get; set; }
    bool ShowTypes { get; set; }

    /// <summary>
    /// Whether each row keeps a free space at its end, where a viewer can draw the mark of the favorites.
    /// The generator does not write this mark.
    /// </summary>
    bool ShowFavorites { get; set; }
}
