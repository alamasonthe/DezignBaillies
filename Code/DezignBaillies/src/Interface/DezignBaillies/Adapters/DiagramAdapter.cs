using System.IO;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;

namespace DezignBaillies.Adapters;

public class DiagramAdapter(IDatabaseExplorationService exploration, IDatabaseDiagramService diagrams, IDiagramStorage storage)
{
    public event Action<string>? StatusChanged;

    public void ShowStatus(string status) => StatusChanged?.Invoke(status);

    public IList<int> AvailableLevels => exploration.AvailableLevels;

    /// <returns>The structure, whether it is large, the number of levels and the options of the settings, or the reason of the failure.</returns>
    public async Task<(IDatabaseStructure? Structure, bool IsLarge, int Levels, IDiagramOptions? Options, string? Error)> LoadAsync(IDatabase database)
    {
        try
        {
            var structure = await exploration.LoadStructureAsync(database);
            return (structure, await exploration.IsLargeAsync(structure), await exploration.GetDefaultLevelsAsync(),
                await diagrams.GetDefaultOptionsAsync(), null);
        }
        catch (Exception error)
        {
            // Entity Framework reports a storage problem with several types of exception.
            return (null, false, 0, null, error.Message);
        }
    }

    /// <summary>Rules to move from table to table.</summary>
    public IDatabaseExplorationService Exploration => exploration;

    public IDiagramOptions CreateOptions(DiagramLayoutEnum layout, bool showTypes) => diagrams.CreateOptions(layout, showTypes);

    /// <param name="name">Name shown to the user.</param>
    /// <returns>The diagram without its viewer, or the reason of the failure.</returns>
    public async Task<(IDatabaseDiagram? Diagram, string? Error)> GenerateAsync(string name, IDiagramContent content, IDiagramOptions options)
    {
        StatusChanged?.Invoke($"Generating diagram for \"{name}\"...");
        try
        {
            var diagram = await diagrams.GenerateAsync(content, options);
            StatusChanged?.Invoke($"Diagram for \"{name}\" generated.");
            return (diagram, null);
        }
        catch (Exception error)
        {
            // The generator comes from a module, so any exception is possible.
            StatusChanged?.Invoke($"Diagram for \"{name}\" failed.");
            return (null, error.Message);
        }
    }

    /// <returns>The reason of the failure, or null when the diagram has its viewer.</returns>
    public async Task<string?> CreateViewerAsync(string name, IDatabaseDiagram diagram)
    {
        try
        {
            diagram.Viewer = await diagrams.CreateViewerAsync(diagram);
            return null;
        }
        catch (Exception error)
        {
            // The viewer comes from a module too.
            StatusChanged?.Invoke($"Diagram for \"{name}\" failed.");
            return error.Message;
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
