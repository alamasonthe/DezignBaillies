using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Databases;

public interface IDatabaseDiagramService
{
    /// <summary>Returns the options of the settings. A missing or invalid value gives the horizontal layout, or shows the types and all the marks.</summary>
    Task<IDiagramOptions> GetDefaultOptionsAsync();

    IDiagramOptions CreateOptions(DiagramLayoutEnum layout, bool showTypes, IList<ColumnMarkEnum> marks);

    /// <summary>Generates a diagram in the background. Its viewer is not created.</summary>
    Task<IDatabaseDiagram> GenerateAsync(IDiagramContent content, IDiagramOptions options);

    /// <summary>
    /// Creates the viewer of a diagram, in the thread of the caller.
    /// It can also be an <see cref="IExplorableViewer"/> and an <see cref="IMarkableViewer"/>.
    /// </summary>
    Task<object> CreateViewerAsync(IDatabaseDiagram diagram);
}
