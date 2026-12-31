using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using DesignSystem.Icons;
using DezignBaillies.Application;
using DezignBaillies.Services;
using DezignBaillies.Views.DialogHost;
using DezignBaillies.Views.PageHost;
using TestSupport;
using Xunit;
using static Unit.PageElements;

namespace Unit;

/// <summary>The right panel of a table: its SQL text, its data, and its larger size.</summary>
internal static class FirstRowsChecks
{
    internal static async Task CheckAsync()
    {
        var structures = new DatabaseStructureServiceStub { Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions() };
        using var analysis = new AnalysisService(structures, new StatusService());
        var setup = new WorkspaceSetup { Structures = structures };
        var workspace = setup.Create(new EntityFactory().CreateDatabase(1, "Sales", null, null, null), true, analysis);
        var page = new WorkspacePage(workspace, new MessageDialog(), new FileDialog());
        await workspace.OpenAsync();
        page.Measure(new Size(1000, 600));
        page.Arrange(new Rect(0, 0, 1000, 600));
        await Dispatcher.Yield(DispatcherPriority.Background);

        // The menu of a row opens the data.
        var row = (Button)((DockPanel)VisualTreeHelper.GetChild(Find<ItemsControl>(page, "TableList").ItemContainerGenerator.ContainerFromIndex(0), 0)).Children[2];
        var menu = row.ContextMenu!;
        menu.PlacementTarget = row;
        var choice = Assert.IsType<MenuItem>(Assert.Single(menu.Items));
        Assert.Equal("Show first 100 rows", choice.Header);
        choice.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        page.UpdateLayout();
        var tabs = Find<TabControl>(page, "ContentTabs");
        Assert.Equal((1, "Table1"), (tabs.SelectedIndex, setup.Executions.Names));

        var panel = Find<FirstRowsPanel>(page, "DataContent");
        var grid = Find<DataGrid>(panel, "RowList");
        var (refresh, cancel) = (Find<Button>(panel, "RefreshButton"), Find<Button>(panel, "CancelButton"));
        Assert.Equal((false, true), (refresh.IsEnabled, cancel.IsEnabled));
        setup.Executions.Answer(["order_id", "Text"], ["1", null], ["2", "NULL"], ["3", "a\nb"]);
        page.UpdateLayout();
        await Dispatcher.Yield(DispatcherPriority.Background);
        Assert.Equal((true, false, 3), (refresh.IsEnabled, cancel.IsEnabled, grid.Items.Count));
        Assert.Equal("First 3 rows. There may be more.", Find<TextBlock>(panel, "Message").Text);
        Assert.Equal(["order_id", "Text"], grid.Columns.Select(column => ((TextBlock)column.Header).Text));

        // NULL looks different from the same word.
        var (missing, word) = (GetCell(grid, 0), GetCell(grid, 1));
        Assert.Equal(("NULL", FontStyles.Italic, "NULL", FontStyles.Normal), (missing.Text, missing.FontStyle, word.Text, word.FontStyle));
        Assert.Equal("a\nb", GetCell(grid, 2).ToolTip);

        // The larger panel hides the diagram, whose browser would cover it.
        var (enlarge, border, diagram) = (Find<Button>(page, "EnlargeButton"), Find<Border>(page, "SqlPanel"), Find<Grid>(page, "DiagramArea"));
        var width = border.ActualWidth;
        foreach (var name in new[] { (string)enlarge.Content, (string)refresh.Content, (string)cancel.Content })
            Assert.NotNull(new IconService().FindIcon(name));
        enlarge.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        page.UpdateLayout();
        Assert.Equal((Visibility.Hidden, "Show the diagram again"), (diagram.Visibility, enlarge.ToolTip));
        Assert.True(border.ActualWidth > width + 200);
        enlarge.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        page.UpdateLayout();
        Assert.Equal((Visibility.Visible, width), (diagram.Visibility, border.ActualWidth));

        // The SQL text of the same table, then a procedure, which has no data.
        tabs.SelectedIndex = 0;
        page.UpdateLayout();
        Assert.Equal((0, "CREATE TABLE Table1"), (workspace.Content.SelectedTab, Find<DezignBaillies.Views.Controls.TextViewer>(Find<SqlPanel>(page, "SqlContent"), "Viewer").Text));
        tabs.SelectedIndex = 1;
        workspace.Selection.ShowTables(workspace.Selection.StoredProcedures.Items[0]);
        page.UpdateLayout();
        Assert.Equal((0, Visibility.Collapsed), (tabs.SelectedIndex, Find<TabItem>(page, "DataTab").Visibility));
        workspace.Selection.Show(workspace.Selection.Tables.Items[1]);
        page.UpdateLayout();
        Assert.Equal((1, Visibility.Visible, "Table1 Table2"), (tabs.SelectedIndex, Find<TabItem>(page, "DataTab").Visibility, setup.Executions.Names));
        cancel.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Equal("The reading was canceled.", workspace.Content.FirstRows.Message);
        page.Dispose();
    }

    private static TextBlock GetCell(DataGrid grid, int row) => (TextBlock)grid.Columns[1].GetCellContent(grid.Items[row]);
}
