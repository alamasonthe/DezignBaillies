using System.Windows;
using System.Windows.Controls;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Workspace;

namespace DezignBaillies.Views.PageHost;

/// <summary>An open database: the bar with its tools, and the page of the selected tool.</summary>
public sealed partial class DatabasePage : UserControl, IDisposable
{
    private WorkspaceViewModel _workspace;

    public event Action? CloseRequested;

    public DatabasePage(WorkspaceViewModel workspace, IMessageDialog messages, IFileDialog files)
    {
        InitializeComponent();
        _workspace = workspace;
        DataContext = workspace;
        Diagram = new DiagramPage(workspace, messages, files);
        DiagramTab.Content = Diagram;
        Documentation = new DocumentationPage(workspace, messages, files);
        DocumentationTab.Content = Documentation;
    }

    public DiagramPage Diagram { get; set; }

    public DocumentationPage Documentation { get; set; }

    /// <returns>False when the user wants to stay on the page to finish a perspective.</returns>
    public bool ConfirmClose() => Diagram.ConfirmClose();

    public void Dispose()
    {
        Diagram.Dispose();
        Documentation.Dispose();
        _workspace.Dispose();
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (ConfirmClose())
            CloseRequested?.Invoke();
    }

    private async void GetStructure_Click(object sender, RoutedEventArgs e) => await _workspace.GetStructureAsync();
}
