using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Comparison;
using DezignBaillies.ViewModels.Databases;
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
        comparison.Choices.Script.PropertyChanged += (_, _) => ShowScript(comparison.Choices.Script.IsOpen);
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

    private async void Analyze_Click(object sender, RoutedEventArgs e) => await _comparison.AnalyzeAsync((DatabaseItemViewModel)((FrameworkElement)sender).DataContext);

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

    #region Script

    private GridLength _listWidth;
    private GridLength _detailsWidth;

    private MigrationScriptViewModel Script => _comparison.Choices.Script;

    /// <summary>Asks before the changes of the user in the script are lost.</summary>
    public bool ConfirmClose() => ConfirmLoss("Discard");

    private bool ConfirmLoss(string acceptText) => !Script.HasUnsavedChanges
        || _messages.Confirm("Script", "Your changes in the script are not saved. They will be lost.", acceptText);

    // The three parts stay side by side, even in the smallest window. The user can give more room to one of them.
    private void ShowScript(bool isShown)
    {
        if (isShown == ScriptColumn.Width.Value > 0)
            return;

        if (isShown)
            (_listWidth, _detailsWidth) = (ListColumn.Width, DetailsColumn.Width);
        ListColumn.Width = isShown ? new GridLength(8, GridUnitType.Star) : _listWidth;
        DetailsColumn.Width = isShown ? new GridLength(8, GridUnitType.Star) : _detailsWidth;
        ScriptColumn.Width = isShown ? new GridLength(12, GridUnitType.Star) : new GridLength(0);
        (ListColumn.MinWidth, DetailsColumn.MinWidth, ScriptColumn.MinWidth) = isShown ? (140, 90, 170) : (230, 200, 0);
    }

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

    private void Expander_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is ComparisonRowViewModel row)
            Expand(row, !row.IsExpanded);
    }

    private void Part_Click(object sender, RoutedEventArgs e)
    {
        _comparison.List.OpenPart((ComparisonRowViewModel)((FrameworkElement)sender).DataContext);
        if (_comparison.List.SelectedRow is { } selected)
            Select(selected);
    }

    // The Space key changes the check box. As in a tree: Right expands, Left collapses, or goes to the parent.
    private void Rows_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && _comparison.Choices.CanChoose && RowList.SelectedItem is ComparisonRowViewModel { CanChoose: true } chosen)
        {
            e.Handled = true;
            chosen.IsChosen = chosen.IsChosen != true;
            return;
        }

        if (e.Key is not (Key.Left or Key.Right) || RowList.SelectedItem is not ComparisonRowViewModel row)
            return;

        e.Handled = true;
        if (row.HasParts && row.IsExpanded != (e.Key == Key.Right))
            Expand(row, e.Key == Key.Right);
        else if (row.Level > 0 && e.Key == Key.Left)
            Select(_comparison.List.Rows.Take(_comparison.List.Rows.IndexOf(row)).Last(item => item.Level < row.Level));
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
