namespace DezignBaillies.Contracts.Databases;

public interface IDatabaseDiagramService
{
    /// <summary>
    /// Generates the diagram of an analyzed database in the background, then creates its viewer in the thread of the caller.
    /// </summary>
    Task<IDatabaseDiagram> OpenAsync(IDatabase database);
}
