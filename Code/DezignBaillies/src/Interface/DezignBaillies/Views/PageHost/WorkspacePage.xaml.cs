using System.Windows;
using System.Windows.Controls;
using DezignBaillies.Adapters;
using DezignBaillies.Views.DialogHost;

namespace DezignBaillies.Views.PageHost;

/// <summary>Shows the diagram of a database, with the viewer of a module, and the actions on this database.</summary>
public sealed partial class WorkspacePage : UserControl, IDisposable
{
    private WorkspaceAdapter _workspace;

    public event Action? CloseRequested;

    public WorkspacePage(WorkspaceAdapter workspace)
    {
        InitializeComponent();
        _workspace = workspace;
        _workspace.DiagramFailed += ShowDiagramError;
        DataContext = workspace;
    }

    public void Dispose()
    {
        _workspace.DiagramFailed -= ShowDiagramError;
        _workspace.Dispose();
    }

    private void ShowDiagramError(string message) =>
        DialogService.ShowError(Window.GetWindow(this)!, "Diagram", message);

    private async void Analyze_Click(object sender, RoutedEventArgs e) => await _workspace.AnalyzeAsync();

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this)!;

        // An analysis may replace the diagram while the dialog is open.
        var diagram = _workspace.Diagram!;
        if (DiagramPathAdapter.Browse(window, _workspace.Name, diagram) is not { } path)
            return;

        if (await _workspace.SaveAsync(diagram, path) is { } error)
            DialogService.ShowError(window, "Save diagram", $"The diagram could not be saved to \"{path}\": {error}");
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        CloseRequested?.Invoke();
    }
}
