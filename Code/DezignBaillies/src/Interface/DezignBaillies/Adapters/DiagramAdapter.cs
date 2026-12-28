using System.IO;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Adapters;

public class DiagramAdapter(IDatabaseDiagramService diagrams, IDiagramStorage storage)
{
    public event Action<string>? StatusChanged;

    /// <returns>The diagram, or the reason of the failure.</returns>
    public async Task<(IDatabaseDiagram? Diagram, string? Error)> OpenAsync(IDatabase database)
    {
        StatusChanged?.Invoke($"Generating diagram for \"{database.Name}\"...");
        try
        {
            var diagram = await diagrams.OpenAsync(database);
            StatusChanged?.Invoke($"Diagram for \"{database.Name}\" generated.");
            return (diagram, null);
        }
        catch (Exception error)
        {
            // The generator and the viewer come from modules, so any exception is possible.
            StatusChanged?.Invoke($"Diagram for \"{database.Name}\" failed.");
            return (null, error.Message);
        }
    }

    /// <returns>The reason of the failure, or null when the file is written.</returns>
    public async Task<string?> SaveAsync(IDatabaseDiagram diagram, string path)
    {
        try
        {
            await storage.SaveAsync(path, diagram.Text);
            StatusChanged?.Invoke($"Diagram saved to \"{Path.GetFileName(path)}\".");
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return "Access to this file or folder is denied.";
        }
        catch (IOException error)
        {
            return error.Message;
        }
    }
}
