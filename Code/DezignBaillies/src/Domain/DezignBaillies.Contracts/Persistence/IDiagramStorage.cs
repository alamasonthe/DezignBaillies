namespace DezignBaillies.Contracts.Persistence;

/// <summary>Temporary: keeps the diagrams in files until the application can show them.</summary>
public interface IDiagramStorage
{
    /// <summary>Saves a diagram and replaces the previous one with the same name and format.</summary>
    /// <returns>The path of the file.</returns>
    Task<string> SaveAsync(string name, string format, string diagram);
}
