using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DezignBaillies.Contracts.Documentation;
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
        if ((e.OriginalSource as FrameworkElement)?.DataContext is ISheetLink link)
            _workspace.Documentation.Show(link.Target);
    }

    private void SqlText_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        SheetScroll.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        ExportMenu.PlacementTarget = ExportButton;
        ExportMenu.IsOpen = true;
    }

    private async void Format_Click(object sender, RoutedEventArgs e) =>
        await ExportAsync((IDocumentationFormat)((FrameworkElement)e.OriginalSource).DataContext);

    private async Task ExportAsync(IDocumentationFormat format)
    {
        var title = $"Export documentation, {format.Name}";
        if (ChoosePath(format, title) is not { } path)
            return;

        var documentation = _workspace.Documentation;
        var (files, existingCount) = await documentation.CreateFilesAsync(format, path);

        // For an only file, Windows has already asked.
        if (format.FileExtension is null && existingCount > 0 && !_messages.Confirm(title,
            $"The folder \"{path}\" already contains {existingCount} of the {files.Count} files to write. They will be replaced. Its other files stay unchanged.", "Replace"))
            return;

        if (await documentation.SaveAsync(files, path) is { } error)
            _messages.ShowError(title, $"The documentation could not be entirely exported to \"{path}\": {error}");
    }

    // A format with several files has its own folder, so it never mixes them with other ones.
    private string? ChoosePath(IDocumentationFormat format, string title)
    {
        var name = $"{_workspace.Documentation.DatabaseName} documentation";
        if (format.FileExtension is { } extension)
            return _files.ChooseFileToSave(title, FilePathService.GetFilter($"{format.Name} document", extension), FilePathService.GetFileName(name, extension), extension);

        return _files.ChooseFolder($"Choose where to create the folder \"{FilePathService.GetFolderName(name)}\"") is { } folder
            ? Path.Combine(folder, FilePathService.GetFolderName(name))
            : null;
    }
}
