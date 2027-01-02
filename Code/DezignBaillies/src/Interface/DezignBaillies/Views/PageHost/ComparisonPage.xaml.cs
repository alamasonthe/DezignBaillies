using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Comparison;
using DezignBaillies.ViewModels.Sections;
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
        comparison.Choices.Script.PropertyChanged += (_, _) => SetWidths();
        comparison.Details.PropertyChanged += (_, _) => PlaceDetails();
        comparison.PropertyChanged += (_, _) => PlaceMessage();
        PlaceDetails();
        PlaceMessage();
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

    private async void GetStructure_Click(object sender, RoutedEventArgs e) => await _comparison.GetStructureAsync();

    private void HideAlert_Click(object sender, RoutedEventArgs e) => _comparison.HideAlert();

    // Without it, the list would expand the row.
    private void Selector_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        ((ISectionListViewModel)_comparison.List).SelectedRow = DifferenceRows.GetRow((Button)sender);
        DifferenceRows.FocusSelectedRow();
    }

    private void Filter_Click(object sender, RoutedEventArgs e) => FilterPopup.IsOpen = true;

    // The click that closes the choices must not open them again.
    private void FilterPopup_Opened(object? sender, EventArgs e)
    {
        FilterButton.IsHitTestVisible = false;
        FilterList.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    private void FilterPopup_Closed(object? sender, EventArgs e) => FilterButton.IsHitTestVisible = true;

    private void FilterPopup_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;

        e.Handled = true;
        FilterPopup.IsOpen = false;
        FilterButton.Focus();
    }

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

    // Without SQL text, the values take the whole height.
    private void PlaceDetails()
    {
        var hasTexts = _comparison.Details.Lines is not null;
        SqlTexts.Visibility = hasTexts ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetRowSpan(ValueTable, hasTexts ? 1 : 2);
    }

    // The message is under the search field when there is one.
    private void PlaceMessage()
    {
        var hasList = _comparison.List.HasResult;
        Grid.SetColumnSpan(MessageText, hasList ? 1 : 3);
        MessageText.VerticalAlignment = hasList ? VerticalAlignment.Top : VerticalAlignment.Center;
        MessageText.Margin = hasList ? new Thickness(24, 120, 24, 0) : new Thickness(24);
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

    private void Part_Click(object sender, RoutedEventArgs e)
    {
        _comparison.List.OpenPart((ComparisonRowViewModel)((FrameworkElement)sender).DataContext);
        DifferenceRows.FocusSelectedRow();
    }

    // The Space key changes the check box.
    private void Rows_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space || !_comparison.Choices.CanChoose || _comparison.List.SelectedRow is not { CanChoose: true } chosen)
            return;

        e.Handled = true;
        chosen.IsChosen = chosen.IsChosen != true;
    }

    #endregion
}
