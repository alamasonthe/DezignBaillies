namespace DezignBaillies.Contracts.Persistence;

public interface IDiagramStorage
{
    /// <summary>Writes a diagram in a file. When the writing fails, an existing file stays unchanged.</summary>
    Task SaveAsync(string path, string diagram);
}
