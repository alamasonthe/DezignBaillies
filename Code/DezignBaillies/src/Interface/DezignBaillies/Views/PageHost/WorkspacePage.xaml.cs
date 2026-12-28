using System.Windows;
using System.Windows.Controls;

namespace DezignBaillies.Views.PageHost;

/// <summary>Shows the diagram of a database, with the viewer of a module.</summary>
public sealed partial class WorkspacePage : UserControl, IDisposable
{
    public event Action? CloseRequested;

    public WorkspacePage(string databaseName, object viewer)
    {
        InitializeComponent();
        DatabaseName.Text = databaseName;
        Viewer.Content = viewer;
    }

    public void Dispose()
    {
        (Viewer.Content as IDisposable)?.Dispose();
        Viewer.Content = null;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        CloseRequested?.Invoke();
    }
}
