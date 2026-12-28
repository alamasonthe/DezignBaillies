using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Databases;

public interface IDatabaseDiagramService
{
    /// <summary>Returns the options of the settings. A missing or invalid value gives the horizontal layout, or shows the types.</summary>
    Task<IDiagramOptions> GetDefaultOptionsAsync();

    IDiagramOptions CreateOptions(DiagramLayoutEnum layout, bool showTypes);

    /// <summary>
    /// Generates the diagram of a structure in the background, then creates its viewer in the thread of the caller.
    /// </summary>
    Task<IDatabaseDiagram> OpenAsync(IDatabaseStructure structure, IDiagramOptions options);
}
