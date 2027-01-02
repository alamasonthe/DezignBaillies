using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DezignBaillies.Views.Controls;
using DezignBaillies.Views.DialogHost;
using DezignBaillies.Views.PageHost;
using TestSupport;
using Xunit;

namespace Unit;

internal static class ComparisonPageChecks
{
    internal static async Task CheckAsync()
    {
        using var comparison = await new ComparisonSetup().CreateWithDifferencesAsync();
        using var page = new ComparisonPage(comparison, new MessageDialog(), new FileDialog());
        var window = new Window { Content = page, Width = 800, Height = 600, ShowInTaskbar = false, ShowActivated = false };
        window.Show();
        var (reference, compared, rows) = ((ComboBox)page.FindName("ReferenceBox"), (ComboBox)page.FindName("ComparedBox"), (ListBox)((SectionList)page.FindName("DifferenceRows")).FindName("RowList"));

        // The controls keep their selection when their list is replaced.
        async Task CheckSelectionAsync()
        {
            await Dispatcher.Yield(DispatcherPriority.Background);
            Assert.Same(comparison.Reference, reference.SelectedItem);
            Assert.Same(comparison.Compared, compared.SelectedItem);
            Assert.Equal((comparison.References.IndexOf(comparison.Reference!), 0), (reference.SelectedIndex, compared.SelectedIndex));
            Assert.NotNull(rows.SelectedItem);
            Assert.Same(comparison.List.SelectedRow, rows.SelectedItem);
        }

        await CheckSelectionAsync();
        var buttons = ClickChecks.CheckButtons(page);
        Assert.All(new[] { "BackButton", "AnalyzeFromAlertButton", "HideAlertButton", "SwapButton", "FilterButton", "ScriptButton", "WholeHeading" }, name => Assert.Contains(name, buttons));
        await comparison.SwapAsync();
        await CheckSelectionAsync();
        await comparison.RefreshAsync();
        await CheckSelectionAsync();
        await comparison.GetStructureAsync();
        await CheckSelectionAsync();
        ((SearchField)page.FindName("SearchBox")).Text = "orderlist";
        await CheckSelectionAsync();
        Assert.Equal("dbo.OrderList", comparison.List.SelectedRow?.Name);

        // The script is beside the details, and what the user types reaches the view model.
        await comparison.Choices.OpenScriptAsync();
        await CheckSelectionAsync();
        var (details, panel, editor) = ((Grid)page.FindName("Details"), (Border)page.FindName("ScriptPanel"), (ScriptEditor)page.FindName("ScriptText"));
        buttons = ClickChecks.CheckButtons(page);
        Assert.All(new[] { "SaveScriptButton", "CopyScriptButton", "CloseScriptButton" }, name => Assert.Contains(name, buttons));
        window.Width = 480;
        window.UpdateLayout();
        Assert.True(details.ActualWidth > 80 && panel.ActualWidth > 160 && rows.ActualWidth > 130, $"{rows.ActualWidth}, {details.ActualWidth}, {panel.ActualWidth}");
        Assert.True(panel.TranslatePoint(new Point(panel.ActualWidth, 0), page).X <= page.ActualWidth);
        var text = (ICSharpCode.AvalonEdit.TextEditor)editor.FindName("Editor");
        text.Text = "wrong";
        await comparison.Choices.Script.Checking;
        Assert.Equal(("wrong", 1), (comparison.Choices.Script.Text, editor.Errors?.Count));
        ((Button)page.FindName("ShowErrorButton")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert.Equal(2, text.CaretOffset);
        comparison.Choices.Script.Close();
        window.UpdateLayout();
        Assert.Equal((Visibility.Collapsed, 0), (panel.Visibility, panel.ActualWidth));
        window.Close();
    }
}
