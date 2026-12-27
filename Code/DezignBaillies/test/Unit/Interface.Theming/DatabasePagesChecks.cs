using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DezignBaillies.Adapters;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Views.DialogHost.Pages.DatabaseName;
using DezignBaillies.Views.PageHost;
using Xunit;

namespace Unit;

// WPF allows one application per process, so ThemingTests runs these checks in its own thread.
internal static class DatabasePagesChecks
{
    internal static async Task CheckWelcomePageAsync()
    {
        var databases = new DatabasesAdapterTests.DatabasesStub();
        var page = new WelcomePage { Databases = new DatabasesAdapter(databases, databases, new FeatureCatalog()) };
        CheckPanels(page, null);

        await page.LoadAsync();
        CheckPanels(page, "EmptyPanel");

        databases.Add("Sales", "sqlite");
        databases.Add("Archives", "sqlite");
        await page.LoadAsync();
        CheckPanels(page, "ListPanel");
        CheckList(page, "Archives", "Sales");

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

    internal static async Task CheckNamePageAsync()
    {
        var names = new List<string>();
        var page = new DatabaseNamePage("Sales", name =>
        {
            names.Add(name);
            return name switch
            {
                "Sales" => Task.FromResult<string?>("Already used."),
                "Broken" => throw new InvalidOperationException("Disk full."),
                _ => Task.FromResult<string?>(null)
            };
        });
        var name = Find<TextBox>(page, "NameBox");
        var error = Find<TextBlock>(page, "ErrorText");
        Assert.Equal("Sales", name.Text);

        Assert.False(await page.SaveAsync());
        Assert.Equal("Already used.", error.Text);

        name.Text = "Broken";
        Assert.Empty(error.Text);
        Assert.False(await page.SaveAsync());
        Assert.Equal("The database could not be saved: Disk full.", error.Text);

        name.Text = "Archives";
        Assert.True(await page.SaveAsync());
        Assert.Equal(["Sales", "Broken", "Archives"], names);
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
