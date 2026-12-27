using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Adapters;

public class DiagramAdapter(IDatabaseDiagramService diagrams)
{
    public event Action<string>? StatusChanged;

    /// <returns>The reason of the failure, or null when the diagram is saved.</returns>
    public async Task<string?> GenerateAsync(IDatabase database)
    {
        StatusChanged?.Invoke($"Generating diagram for \"{database.Name}\"...");
        try
        {
            var path = await diagrams.GenerateAsync(database);
            StatusChanged?.Invoke($"Diagram saved: {path}");
            return null;
        }
        catch (Exception error)
        {
            // The generator comes from a module, so any exception is possible.
            StatusChanged?.Invoke($"Diagram for \"{database.Name}\" failed.");
            return error.Message;
        }
    }
}
