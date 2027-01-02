namespace DezignBaillies.Contracts.Diagrams;

/// <summary>Choices of the user that apply to any diagram format. A generator ignores the ones it cannot respect.</summary>
public interface IDiagramOptions
{
    DiagramLayoutEnum Layout { get; set; }
    bool ShowTypes { get; set; }

    /// <summary>
    /// Kinds of marks to show. Each row keeps a free space at its end for each of them, where a viewer can draw it.
    /// The generator does not write the marks.
    /// </summary>
    IList<DiagramColumnMarkEnum> Marks { get; set; }
}
