using DezignBaillies.Contracts.Contributions;

namespace MermaidWPF;

public class DiagramVisualization : IDiagramVisualization
{
    public object? GetSettingsPage(string settingsJson) => null;

    public async Task<object?> GetViewerAsync(string diagram)
    {
        return new DiagramViewer(await OfflineBrowser.CreateEnvironmentAsync(), diagram);
    }
}
