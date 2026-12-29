using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DezignBaillies.Adapters;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Views.PageHost;

/// <summary>Compares the structures of two saved databases.</summary>
public sealed partial class ComparisonPage : UserControl, IDisposable
{
    private ComparisonAdapter _comparison;

    public event Action? CloseRequested;

    public ComparisonPage(ComparisonAdapter comparison)
    {
        InitializeComponent();
        _comparison = comparison;
        DataContext = comparison;
        Loaded += (_, _) => ReferenceBox.Focus();
    }

    public Task RefreshAsync(int? openedId = null) => _comparison.RefreshAsync(openedId);

    /// <summary>The page itself then tells how the analysis of this database ends.</summary>
    public bool IsAbout(IDatabase database) => _comparison.Reference?.Database.Id == database.Id || _comparison.Compared?.Database.Id == database.Id;

    public void Dispose() => _comparison.Dispose();

    private void Back_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    private async void Swap_Click(object sender, RoutedEventArgs e) => await _comparison.SwapAsync();

    private async void Analyze_Click(object sender, RoutedEventArgs e) => await _comparison.AnalyzeAsync((DatabaseItemAdapter)((FrameworkElement)sender).DataContext);

    private async void AnalyzeBoth_Click(object sender, RoutedEventArgs e) => await _comparison.AnalyzeAsync();

    private void AcceptOldAnalyses_Click(object sender, RoutedEventArgs e) => _comparison.AcceptOldAnalyses();

    private void Filter_Click(object sender, RoutedEventArgs e) => FilterPopup.IsOpen = true;

    private void FilterPopup_Opened(object? sender, EventArgs e) => FilterList.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));

    private void FilterPopup_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;

        e.Handled = true;
        FilterPopup.IsOpen = false;
        FilterButton.Focus();
    }

    private void Expander_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is ComparisonRowAdapter row)
            Expand(row, !row.IsExpanded);
    }

    private void Part_Click(object sender, RoutedEventArgs e)
    {
        _comparison.OpenPart((ComparisonRowAdapter)((FrameworkElement)sender).DataContext);
        if (_comparison.SelectedRow is { } selected)
            Select(selected);
    }

    // As in a tree: Right expands, Left collapses, or goes to the parent.
    private void Rows_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Left or Key.Right) || RowList.SelectedItem is not ComparisonRowAdapter row)
            return;

        e.Handled = true;
        if (row.HasParts && row.IsExpanded != (e.Key == Key.Right))
            Expand(row, e.Key == Key.Right);
        else if (row.Level > 0 && e.Key == Key.Left)
            Select(_comparison.Rows.Take(_comparison.Rows.IndexOf(row)).Last(item => item.Level < row.Level));
    }

    private void Expand(ComparisonRowAdapter row, bool isExpanded)
    {
        _comparison.Expand(row, isExpanded);
        if (_comparison.SelectedRow is { } selected)
            Select(selected);
    }

    // The keyboard continues from this row, even when the list is new.
    private void Select(ComparisonRowAdapter row)
    {
        _comparison.SelectedRow = row;
        RowList.ScrollIntoView(row);
        RowList.UpdateLayout();
        (RowList.ItemContainerGenerator.ContainerFromItem(row) as ListBoxItem)?.Focus();
    }

    // The selected row may be out of sight after a search.
    private void Rows_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RowList.SelectedItem is { } row)
            RowList.ScrollIntoView(row);
    }
}
