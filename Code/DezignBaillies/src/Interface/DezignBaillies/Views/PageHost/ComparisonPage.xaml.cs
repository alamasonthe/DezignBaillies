using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Comparison;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Views.PageHost;

/// <summary>Compares the structures of two saved databases.</summary>
public sealed partial class ComparisonPage : UserControl, IDisposable
{
    private ComparisonViewModel _comparison;
    private IMessageDialog _messages;
    private IFileDialog _files;

    public event Action? CloseRequested;

    public ComparisonPage(ComparisonViewModel comparison, IMessageDialog messages, IFileDialog files)
    {
        _messages = messages;
        _files = files;
        InitializeComponent();
        _comparison = comparison;
        DataContext = comparison;
        Loaded += (_, _) => ReferenceBox.Focus();

        // Under the button, with the same right side.
        FilterPopup.CustomPopupPlacementCallback = (popup, button, _) => [new CustomPopupPlacement(new Point(button.Width - popup.Width, button.Height + 3), PopupPrimaryAxis.Horizontal)];
        comparison.List.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == "")
                ShowRows();
        };
        ShowRows();
        comparison.Choices.Script.PropertyChanged += (_, _) => SetWidths();
    }

    public Task RefreshAsync(int? openedId = null) => _comparison.RefreshAsync(openedId);

    /// <summary>The page itself then tells how the analysis of this database ends.</summary>
    public bool IsAbout(IDatabase database) => _comparison.Reference?.Database.Id == database.Id || _comparison.Compared?.Database.Id == database.Id;

    public void Dispose() => _comparison.Dispose();

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (ConfirmClose())
            CloseRequested?.Invoke();
    }

    private async void Swap_Click(object sender, RoutedEventArgs e) => await _comparison.SwapAsync();

    private async void ReadAgain_Click(object sender, RoutedEventArgs e) => await _comparison.AnalyzeAsync();

    private void HideAlert_Click(object sender, RoutedEventArgs e) => _comparison.HideAlert();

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

    // The result needs the height more than the heading when there is little of it.
    private void Page_SizeChanged(object sender, SizeChangedEventArgs e) => DatabaseBand.Tag = e.NewSize.Height < 550 ? "Low" : null;

    #region Widths

    private double _listWidth = 416;
    private double _scriptWidth = 410;
    private bool _isResized;

    private void Panels_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged)
            SetWidths();
    }

    // The panels keep their widths while there is room for the details. In a smaller window, both become narrower together.
    private void SetWidths()
    {
        var scriptWidth = Script.IsOpen ? _scriptWidth : 0;
        var room = _isResized ? Panels.ActualWidth - 130 : Panels.ActualWidth * (Script.IsOpen ? 0.72 : 0.5);
        var ratio = Panels.ActualWidth == 0 ? 1 : Math.Clamp(room / (_listWidth + scriptWidth), 0, 1);
        ListColumn.Width = new GridLength(_listWidth * ratio);
        ScriptColumn.Width = new GridLength(scriptWidth * ratio);
        ScriptColumn.MinWidth = Script.IsOpen ? 130 : 0;
    }

    private void Splitter_DragCompleted(object sender, DragCompletedEventArgs e) => KeepWidths();

    private void Splitter_KeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right)
            KeepWidths();
    }

    private void KeepWidths()
    {
        _isResized = true;
        _listWidth = ListColumn.ActualWidth;
        if (Script.IsOpen)
            _scriptWidth = ScriptColumn.ActualWidth;
    }

    // The values leave room for the SQL texts under them.
    private void Details_SizeChanged(object sender, SizeChangedEventArgs e) => Details.RowDefinitions[1].MaxHeight = Math.Max(90, e.NewSize.Height * 0.4);

    #endregion

    #region Script

    private MigrationScriptViewModel Script => _comparison.Choices.Script;

    /// <summary>Asks before the changes of the user in the script are lost.</summary>
    public bool ConfirmClose() => ConfirmLoss("Discard");

    private bool ConfirmLoss(string acceptText) => !Script.HasUnsavedChanges
        || _messages.Confirm("Script", "Your changes in the script are not saved. They will be lost.", acceptText);

    private async void CreateScript_Click(object sender, RoutedEventArgs e)
    {
        await _comparison.Choices.OpenScriptAsync();
        if (Script.IsOpen)
            ScriptText.Editor.TextArea.Focus();
    }

    private void CloseScript_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmLoss("Discard"))
            return;

        Script.Close();
        ScriptButton.Focus();
    }

    private async void WriteAgain_Click(object sender, RoutedEventArgs e)
    {
        if (ConfirmLoss("Replace"))
            await Script.WriteAgainAsync();
    }

    private void CopyScript_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(Script.Text);
        }
        catch (ExternalException)
        {
            _messages.ShowError("Script", "Another application is using the clipboard. Try again.");
        }
    }

    private async void SaveScript_Click(object sender, RoutedEventArgs e) => await SaveScriptAsync();

    private async void Script_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.S || Keyboard.Modifiers != ModifierKeys.Control)
            return;

        e.Handled = true;
        await SaveScriptAsync();
    }

    private async Task SaveScriptAsync()
    {
        if (Script.HasText && _files.ChooseFileToSave("Save script", FilePathService.GetFilter("SQL script", "sql"),
                FilePathService.GetFileName(Script.FileName, "sql"), "sql") is { } path
            && await Script.SaveAsync(path) is { } error)
            _messages.ShowError("Save script", error);
    }

    private void ShowError_Click(object sender, RoutedEventArgs e)
    {
        if (Script.Errors is { Count: > 0 } errors)
            ScriptText.GoTo(errors[0]);
    }

    #endregion

    #region List

    private bool _isShowingRows;

    private IList<ListBox> Lists => [HeadingsAbove, RowList, HeadingsBelow];

    private void Sections_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!e.HeightChanged)
            return;

        // The place of the selected row is known only after the layout.
        ShowRows();
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            foreach (var list in Lists.Where(list => list.SelectedItem is not null))
                list.ScrollIntoView(list.SelectedItem);
        });
    }

    // The headings only stay visible when they leave room for three rows. In a lower window, they scroll with the rows.
    private bool HasRoomForHeadings => (_comparison.List.HeadingsAbove.Count + _comparison.List.HeadingsBelow.Count) * 34 + 3 * 31 <= Sections.ActualHeight;

    // The selected row is in one of the three lists, or in none of them when its section is closed.
    private void ShowRows()
    {
        _isShowingRows = true;
        var list = _comparison.List;
        IList<IList<ComparisonRowViewModel>> contents = HasRoomForHeadings ? [list.HeadingsAbove, list.OpenRows, list.HeadingsBelow] : [[], list.Rows, []];
        foreach (var (box, rows) in Lists.Zip(contents))
        {
            if (box.ItemsSource != rows)
                box.ItemsSource = rows;
            box.SelectedItem = list.SelectedRow is { } selected && rows.Contains(selected) ? selected : null;
        }
        _isShowingRows = false;
    }

    // A click on the check box is not for the row.
    private void Sections_Click(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is Button { DataContext: ComparisonRowViewModel row })
            Expand(row, !row.IsExpanded);
    }

    private void Part_Click(object sender, RoutedEventArgs e)
    {
        _comparison.List.OpenPart((ComparisonRowViewModel)((FrameworkElement)sender).DataContext);
        if (_comparison.List.SelectedRow is { } selected)
            Select(selected);
    }

    // The Space key changes the check box. As in a tree: Right expands, Left collapses, or goes to the parent. Up and Down go through the three lists.
    private void Rows_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && _comparison.Choices.CanChoose && _comparison.List.SelectedRow is { CanChoose: true } chosen)
        {
            e.Handled = true;
            chosen.IsChosen = chosen.IsChosen != true;
            return;
        }

        if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter) || _comparison.List.SelectedRow is not { } row)
            return;

        e.Handled = true;
        var rows = _comparison.List.Rows;
        if (e.Key is Key.Up or Key.Down)
            Select(rows[Math.Clamp(rows.IndexOf(row) + (e.Key == Key.Up ? -1 : 1), 0, rows.Count - 1)]);
        else if (e.Key == Key.Enter)
            Expand(row, !row.IsExpanded);
        else if (row.HasParts && row.IsExpanded != (e.Key == Key.Right))
            Expand(row, e.Key == Key.Right);
        else if (row.Level > 0 && e.Key == Key.Left)
            Select(rows.Take(rows.IndexOf(row)).Last(item => item.Level < row.Level));
    }

    private void Expand(ComparisonRowViewModel row, bool isExpanded)
    {
        _comparison.List.Expand(row, isExpanded);
        if (_comparison.List.SelectedRow is { } selected)
            Select(selected);
    }

    // The keyboard continues from this row, even when the list is new.
    private void Select(ComparisonRowViewModel row)
    {
        _comparison.List.SelectedRow = row;
        if (Lists.FirstOrDefault(box => box.SelectedItem == row) is not { } list)
            return;

        list.ScrollIntoView(row);
        list.UpdateLayout();
        (list.ItemContainerGenerator.ContainerFromItem(row) as ListBoxItem)?.Focus();
    }

    // The selected row may be out of sight after a search.
    private void Rows_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var list = (ListBox)sender;
        if (list.SelectedItem is not ComparisonRowViewModel row)
            return;

        if (!_isShowingRows)
            _comparison.List.SelectedRow = row;
        list.ScrollIntoView(row);
    }

    #endregion
}
