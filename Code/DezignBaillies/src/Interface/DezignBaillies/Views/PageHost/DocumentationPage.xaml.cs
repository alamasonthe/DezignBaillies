using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DezignBaillies.Dtos;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Sections;
using DezignBaillies.ViewModels.Workspace;

namespace DezignBaillies.Views.PageHost;

/// <summary>The documentation of a database: an overview of its objects, then one sheet for each of them.</summary>
public sealed partial class DocumentationPage : UserControl, IDisposable
{
    private WorkspaceViewModel _workspace;
    private IMessageDialog _messages;
    private IFileDialog _files;

    public DocumentationPage(WorkspaceViewModel workspace, IMessageDialog messages, IFileDialog files)
    {
        InitializeComponent();
        _workspace = workspace;
        _messages = messages;
        _files = files;
        _workspace.Documentation.PropertyChanged += ReturnToTop;
        DataContext = workspace;
        Loaded += (_, _) => _workspace.Documentation.Prepare();
    }

    public void Dispose() => _workspace.Documentation.PropertyChanged -= ReturnToTop;

    // Another sheet starts at its top.
    private void ReturnToTop(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == "")
            SheetScroll.ScrollToTop();
    }

    #region Panel

    private void Page_SizeChanged(object sender, SizeChangedEventArgs e) => _workspace.Panels.TotalWidth = e.NewSize.Width - ObjectsSplitter.Width * 2;

    private void Panel_Click(object sender, RoutedEventArgs e) => _workspace.Panels.Toggle((PanelViewModel)((FrameworkElement)sender).DataContext);

    private void Splitter_DragCompleted(object sender, DragCompletedEventArgs e) => _workspace.Panels.CompleteResize();

    // The arrow keys also move a splitter.
    private void Splitter_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => _workspace.Panels.CompleteResize();

    #endregion

    private void Overview_Click(object sender, RoutedEventArgs e) => _workspace.Documentation.Show(null);

    private void Object_Opened(ISectionRowViewModel row)
    {
        if (((ObjectRowViewModel)row).Item is DocumentedItemViewModel item)
            _workspace.Documentation.Show(item.Sheet);
    }

    private void Link_Click(object sender, RoutedEventArgs e)
    {
        if ((e.OriginalSource as FrameworkElement)?.DataContext is DocumentedLinkDto link)
            _workspace.Documentation.Show(link.Target);
    }

    private void SqlText_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        SheetScroll.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        ExportMenu.Items.Clear();
        foreach (var format in _workspace.Documentation.ExportFormats)
        {
            var item = new MenuItem { Header = format.Name };
            item.Click += async (_, _) => await ExportAsync(format);
            ExportMenu.Items.Add(item);
        }
        ExportMenu.PlacementTarget = ExportButton;
        ExportMenu.IsOpen = true;
    }

    private async Task ExportAsync(ExportFormatDto format)
    {
        var title = $"Export documentation, {format.Name}";
        if (ChoosePath(format, title) is not { } path)
            return;

        bool ConfirmReplacement() => _messages.Confirm(title, format.HasSeveralFiles
            ? $"The folder \"{path}\" already contains files. The ones with the same names will be replaced. Its other files stay unchanged."
            : $"The file \"{path}\" already exists. It will be replaced.", "Replace");

        if (await _workspace.Documentation.ExportAsync(format, path, ConfirmReplacement) is { } error)
            _messages.ShowError(title, $"The documentation could not be entirely exported to \"{path}\": {error}");
    }

    // A format with several files has its own folder, so it never mixes them with other ones.
    private string? ChoosePath(ExportFormatDto format, string title)
    {
        var name = $"{_workspace.Documentation.DatabaseName} documentation";
        if (!format.HasSeveralFiles)
            return _files.ChooseFileToSave(title, FilePathService.GetFilter($"{format.Name} document", format.FileExtension), FilePathService.GetFileName(name, format.FileExtension), format.FileExtension, false);

        return _files.ChooseFolder($"Choose where to create the folder \"{FilePathService.GetFolderName(name)}\"") is { } folder
            ? Path.Combine(folder, FilePathService.GetFolderName(name))
            : null;
    }
}
