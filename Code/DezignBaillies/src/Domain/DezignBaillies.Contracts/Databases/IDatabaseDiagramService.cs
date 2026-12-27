namespace DezignBaillies.Contracts.Databases;

public interface IDatabaseDiagramService
{
    /// <summary>Generates the diagram of an analyzed database and saves it in a file, without blocking the caller.</summary>
    /// <returns>The path of the file.</returns>
    Task<string> GenerateAsync(IDatabase database);
}
