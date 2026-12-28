namespace DezignBaillies.Contracts.Databases;

public interface IDatabaseDiagramService
{
    /// <summary>
    /// Generates the diagram of an analyzed database in the background, then creates its viewer in the thread of the caller.
    /// </summary>
    /// <returns>The object to show in the interface. It comes from a module.</returns>
    Task<object> OpenAsync(IDatabase database);
}
