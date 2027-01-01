using System.Collections;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DezignBaillies.ViewModels.Sections;

namespace DezignBaillies.Views.Controls;

/// <summary>A list whose sections open one at a time, with the mouse or the keyboard. Its rows are objects, unless the page gives another template.</summary>
public partial class SectionList : UserControl
{
    private bool _isShowingRows;

    public static DependencyProperty ListProperty { get; set; } = DependencyProperty.Register(nameof(List), typeof(ISectionListViewModel), typeof(SectionList),
        new PropertyMetadata(null, (sender, e) => ((SectionList)sender).Follow((ISectionListViewModel?)e.OldValue, (ISectionListViewModel?)e.NewValue)));

    public static DependencyProperty RowTemplateProperty { get; set; } = DependencyProperty.Register(nameof(RowTemplate), typeof(DataTemplate), typeof(SectionList));

    /// <summary>A click or the Enter key on a row without anything below it.</summary>
    public event Action<ISectionRowViewModel>? RowOpened;

    public SectionList()
    {
        InitializeComponent();
        SetCurrentValue(RowTemplateProperty, Resources["ObjectRow"]);
    }

    public ISectionListViewModel? List
    {
        get => (ISectionListViewModel?)GetValue(ListProperty);
        set => SetValue(ListProperty, value);
    }

    public DataTemplate? RowTemplate
    {
        get => (DataTemplate?)GetValue(RowTemplateProperty);
        set => SetValue(RowTemplateProperty, value);
    }

    private IList<ListBox> Boxes => [HeadingsAbove, RowList, HeadingsBelow];

    /// <summary>The row that contains an element of the screen, or null.</summary>
    public ISectionRowViewModel? GetRow(DependencyObject element) =>
        Boxes.Select(box => ItemsControl.ContainerFromElement(box, element)).OfType<ListBoxItem>().FirstOrDefault()?.DataContext as ISectionRowViewModel;

    /// <summary>The keyboard continues from the selected row, even when the list is new.</summary>
    public void FocusSelectedRow()
    {
        if (List?.SelectedRow is not { } row || Boxes.FirstOrDefault(box => box.SelectedItem == row) is not { } list)
            return;

        list.ScrollIntoView(row);
        list.UpdateLayout();
        (list.ItemContainerGenerator.ContainerFromItem(row) as ListBoxItem)?.Focus();
    }

    private void Follow(ISectionListViewModel? previous, ISectionListViewModel? list)
    {
        if (previous is not null)
            previous.PropertyChanged -= FollowRows;
        if (list is not null)
            list.PropertyChanged += FollowRows;
        ShowRows();
    }

    private void FollowRows(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == "")
            ShowRows();
    }

    private void Rows_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!e.HeightChanged)
            return;

        // The place of the selected row is known only after the layout.
        ShowRows();
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            foreach (var box in Boxes.Where(box => box.SelectedItem is not null))
                box.ScrollIntoView(box.SelectedItem);
        });
    }

    // The headings only stay visible when they leave room for three rows. In a lower window, they scroll with the rows.
    private bool HasRoomForHeadings(ISectionListViewModel list) => (list.HeadingsAbove.Count + list.HeadingsBelow.Count) * 34 + 3 * 31 <= ActualHeight;

    // The selected row is in one of the three lists, or in none of them when its section is closed.
    private void ShowRows()
    {
        if (List is not { } list)
            return;

        _isShowingRows = true;
        IList<IList> contents = HasRoomForHeadings(list) ? [list.HeadingsAbove, list.OpenRows, list.HeadingsBelow] : [new List<object>(), list.Rows, new List<object>()];
        foreach (var (box, rows) in Boxes.Zip(contents))
        {
            if (box.ItemsSource != rows)
                box.ItemsSource = rows;
            box.SelectedItem = list.SelectedRow is { } selected && rows.Contains(selected) ? selected : null;
        }
        _isShowingRows = false;
    }

    // A click on a check box is not for the row.
    private void Rows_Click(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is Button button && GetRow(button) is { } row)
            Open(row);
    }

    // As in a tree: Right expands, Left collapses, or goes to the parent. Up and Down go through the three lists.
    private void Rows_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter) || List?.SelectedRow is not { } row
            || (e.Key == Key.Enter && e.OriginalSource is not ListBoxItem))
            return;

        e.Handled = true;
        var rows = List.Rows.Cast<ISectionRowViewModel>().ToList();
        if (e.Key is Key.Up or Key.Down)
            Select(rows[Math.Clamp(rows.IndexOf(row) + (e.Key == Key.Up ? -1 : 1), 0, rows.Count - 1)]);
        else if (e.Key == Key.Enter)
            Open(row);
        else if (row.HasParts && row.IsExpanded != (e.Key == Key.Right))
            Expand(row, e.Key == Key.Right);
        else if (row.Level > 0 && e.Key == Key.Left)
            Select(rows.Take(rows.IndexOf(row)).Last(item => item.Level < row.Level));
    }

    private void Open(ISectionRowViewModel row)
    {
        if (row.HasParts)
        {
            Expand(row, !row.IsExpanded);
            return;
        }

        Select(row);
        if (row.Level > 0)
            RowOpened?.Invoke(row);
    }

    private void Expand(ISectionRowViewModel row, bool isExpanded)
    {
        List!.Expand(row, isExpanded);
        FocusSelectedRow();
    }

    private void Select(ISectionRowViewModel row)
    {
        List!.SelectedRow = row;
        FocusSelectedRow();
    }

    // The selected row may be out of sight after a search.
    private void Rows_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var box = (ListBox)sender;
        if (box.SelectedItem is not ISectionRowViewModel row)
            return;

        if (!_isShowingRows)
            List!.SelectedRow = row;
        box.ScrollIntoView(row);
    }
}
