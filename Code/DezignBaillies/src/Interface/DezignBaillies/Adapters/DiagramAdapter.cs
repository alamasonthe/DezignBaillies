using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

public class DiagramAdapter(IDatabaseDiagramService diagrams)
{
    public event Action<string>? StatusChanged;

    /// <returns>The viewer of the diagram, or the reason of the failure.</returns>
    public async Task<(object? Viewer, string? Error)> OpenAsync(IDatabase database)
    {
        StatusChanged?.Invoke($"Generating diagram for \"{database.Name}\"...");
        try
        {
            var viewer = await diagrams.OpenAsync(database);
            StatusChanged?.Invoke($"Diagram for \"{database.Name}\" generated.");
            return (viewer, null);
        }
        catch (Exception error)
        {
            // The generator and the viewer come from modules, so any exception is possible.
            StatusChanged?.Invoke($"Diagram for \"{database.Name}\" failed.");
            return (null, error.Message);
        }
    }
}
