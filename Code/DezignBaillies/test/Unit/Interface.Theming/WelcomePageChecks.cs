using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DezignBaillies.Adapters;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Views.PageHost;
using Xunit;

namespace Unit;

// WPF allows one application per process, so ThemingTests runs these checks in its own thread.
internal static class WelcomePageChecks
{
    internal static async Task CheckAsync()
    {
        var databases = new DatabasesAdapterTests.DatabasesStub();
        var page = new WelcomePage { Databases = new DatabasesAdapter(databases, databases, new FeatureCatalog(), TimeProvider.System) };
        CheckPanels(page, null);

        await page.LoadAsync();
        CheckPanels(page, "EmptyPanel");

        databases.Add("Sales", "sqlite");
        databases.Add("Archives", "sqlite");
        await page.LoadAsync();
        CheckPanels(page, "ListPanel");
        CheckList(page, "Archives", "Sales");
        await CheckDiagramAsync(page, databases);

        var search = Find<TextBox>(page, "SearchBox");
        search.Text = " sal ";
        CheckList(page, "Sales");
        Assert.Equal(Visibility.Collapsed, Find<TextBlock>(page, "NoMatch").Visibility);
        search.Text = "unknown";
        CheckList(page);
        Assert.Equal(Visibility.Visible, Find<TextBlock>(page, "NoMatch").Visibility);
        CheckPanels(page, "ListPanel");

        databases.StorageError = "The database is locked.";
        await page.LoadAsync();
        CheckPanels(page, "ErrorPanel");
        Assert.Equal("The database is locked.", Find<TextBlock>(page, "StorageError").Text);
    }

    private static async Task CheckDiagramAsync(WelcomePage page, DatabasesAdapterTests.DatabasesStub databases)
    {
        databases.TableCounts = new Dictionary<int, int> { [1] = 3 };
        var diagrams = new DiagramAdapterTests.DiagramsStub();
        page.Diagrams = new DiagramAdapter(diagrams);
        (string Name, object Viewer)? opened = null;
        page.DiagramOpened += (name, viewer) => opened = (name, viewer);
        await page.LoadAsync();
        page.Measure(new Size(800, 600));
        page.Arrange(new Rect(0, 0, 800, 600));
        page.UpdateLayout();

        var list = Find<ItemsControl>(page, "DatabaseList");
        var rows = list.Items.Cast<object>()
            .Select(item => (ContentPresenter)list.ItemContainerGenerator.ContainerFromItem(item))
            .Select(container => Assert.IsType<Button>(VisualTreeHelper.GetChild(container, 0)))
            .ToList();
        // The analyzed database is now the first one.
        CheckList(page, "Sales", "Archives");
        Assert.Equal([true, false], rows.Select(row => row.IsEnabled));
        Assert.Equal("sqlite  ·  3 tables", AutomationProperties.GetHelpText(rows[0]));

        rows[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("Sales", Assert.Single(diagrams.Requested));
        Assert.Equal(("Sales", diagrams.Viewer), opened);
        Assert.True(list.IsEnabled);
        databases.TableCounts = new Dictionary<int, int>();
    }

    internal static void CheckWorkspace()
    {
        var viewer = new ViewerStub();
        var page = new WorkspacePage("Sales", viewer);
        Assert.Equal("Sales", Find<TextBlock>(page, "DatabaseName").Text);
        Assert.Same(viewer, Find<ContentPresenter>(page, "Viewer").Content);

        page.Dispose();
        page.Dispose();
        Assert.Equal(1, viewer.DisposeCount);
    }

    private sealed class ViewerStub : ContentControl, IDisposable
    {
        public int DisposeCount { get; set; }

        public void Dispose() => DisposeCount++;
    }

    internal static void Run(Func<Task> check)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var frame = new DispatcherFrame();
        var task = check();
        task.ContinueWith(_ => frame.Continue = false, TaskScheduler.FromCurrentSynchronizationContext());
        Dispatcher.PushFrame(frame);
        task.GetAwaiter().GetResult();
    }

    private static void CheckPanels(WelcomePage page, string? visiblePanel)
    {
        foreach (var name in new[] { "ListPanel", "EmptyPanel", "ErrorPanel" })
            Assert.Equal(name == visiblePanel ? Visibility.Visible : Visibility.Collapsed, Find<StackPanel>(page, name).Visibility);
    }

    private static void CheckList(WelcomePage page, params string[] names)
    {
        var items = Find<ItemsControl>(page, "DatabaseList").Items.Cast<DatabaseItemAdapter>();
        Assert.Equal(names, items.Select(item => item.Name));
    }

    private static T Find<T>(FrameworkElement page, string name) => Assert.IsType<T>(page.FindName(name));
}
