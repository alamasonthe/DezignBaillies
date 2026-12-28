using DezignBaillies.Contracts.Persistence;

namespace DiagramFiles;

public class DiagramStorage : IDiagramStorage
{
    public async Task SaveAsync(string path, string diagram)
    {
        // The existing file is replaced only once the new one is complete.
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllTextAsync(temporaryPath, diagram);
            File.Move(temporaryPath, path, true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }
}
