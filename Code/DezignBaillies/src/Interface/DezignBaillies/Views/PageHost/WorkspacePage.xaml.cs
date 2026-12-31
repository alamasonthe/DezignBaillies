using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Workspace;

namespace DezignBaillies.Views.PageHost;

/// <summary>Shows the diagram of a database, with the viewer of a module, and the actions on this database.</summary>
public sealed partial class WorkspacePage : UserControl, IDisposable
{
    private WorkspaceViewModel _workspace;
    private IMessageDialog _messages;
    private IFileDialog _files;
    private Point _pressedPoint;
    private UIElement? _usersButton;

    public event Action? CloseRequested;

    public WorkspacePage(WorkspaceViewModel workspace, IMessageDialog messages, IFileDialog files)
    {
        InitializeComponent();
        _messages = PerspectiveContent.Messages = messages;
        _files = files;
        _workspace = workspace;
        _workspace.DiagramFailed += ShowDiagramError;
        _workspace.TableDragged += DragFromDiagram;
        _workspace.Selection.Views.PropertyChanged += LeaveEmptyTab;
        _workspace.Selection.StoredProcedures.PropertyChanged += LeaveEmptyTab;
        _workspace.Selection.Functions.PropertyChanged += LeaveEmptyTab;
        DataContext = workspace;
        Loaded += (_, _) => FocusSearch();
    }

    // Without diagram, the user first chooses a table.
    private void FocusSearch()
    {
        if (_workspace.Selection.HasStructure && !_workspace.Selection.HasSelection)
            SearchBox.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    #region Panels

    // The grid of the panels itself may be larger than its visible part.
    private void Page_SizeChanged(object sender, SizeChangedEventArgs e) =>
        _workspace.Panels.TotalWidth = e.NewSize.Width - TablesSplitter.Width - SqlSplitter.Width;

    private void Panel_Click(object sender, RoutedEventArgs e) => _workspace.Panels.Toggle((PanelViewModel)((FrameworkElement)sender).DataContext);

    private void Splitter_DragCompleted(object sender, DragCompletedEventArgs e) => _workspace.Panels.CompleteResize();

    private void Enlarge_Click(object sender, RoutedEventArgs e) => _workspace.Panels.ToggleSize();

    // The arrow keys also move a splitter.
    private void Splitter_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => _workspace.Panels.CompleteResize();

    #endregion

    /// <returns>False when the user wants to stay on the page to finish a perspective.</returns>
    public bool ConfirmClose() => PerspectiveContent.ConfirmDiscard();

    public void Dispose()
    {
        _workspace.DiagramFailed -= ShowDiagramError;
        _workspace.TableDragged -= DragFromDiagram;
        _workspace.Selection.Views.PropertyChanged -= LeaveEmptyTab;
        _workspace.Selection.StoredProcedures.PropertyChanged -= LeaveEmptyTab;
        _workspace.Selection.Functions.PropertyChanged -= LeaveEmptyTab;
        _workspace.Dispose();
    }

    private void ShowDiagramError(string message) =>
        _messages.ShowError("Diagram", message);

    private async void Analyze_Click(object sender, RoutedEventArgs e) => await _workspace.AnalyzeAsync();

    private void Layout_Click(object sender, RoutedEventArgs e) => _workspace.Options.SwitchLayout();

    private void Fields_Click(object sender, RoutedEventArgs e)
    {
        FieldsMenu.PlacementTarget = FieldsButton;
        FieldsMenu.IsOpen = true;
    }

    private void FieldsChoice_Click(object sender, RoutedEventArgs e) =>
        _workspace.Options.ColumnDisplay = (ColumnDisplayViewModel)((FrameworkElement)e.OriginalSource).DataContext;

    private void EntireDatabase_Click(object sender, RoutedEventArgs e) => _workspace.Selection.Show(null);

    private void Table_Click(object sender, RoutedEventArgs e) => _workspace.Selection.Show(GetTable(sender));

    // The keyboard goes to the list, then comes back to the same row.
    private void Users_Click(object sender, RoutedEventArgs e)
    {
        _workspace.Selection.Tables.ShowUsers(GetTable(sender));
        _usersButton = (UIElement)sender;
        UsersContent.FocusBack();
    }

    private void Users_Closed()
    {
        _workspace.Selection.Tables.HideUsers();
        _usersButton?.Focus();
    }

    private void Dependent_Opened(DependentItemViewModel item) => _workspace.Selection.ShowTables(item);

    private void Data_Click(object sender, RoutedEventArgs e) => _workspace.ShowData(GetTable(sender));

    private void Dependent_DataRequested(DependentItemViewModel item) => _workspace.ShowData(item);

    private void Dependent_Toggled(DependentItemViewModel item) => _workspace.Selection.Perspectives.Toggle(item);

    // The last view, procedure or function may disappear after an analysis, and its tab with it.
    private void LeaveEmptyTab(object? sender, PropertyChangedEventArgs e)
    {
        if (PanelTabs.SelectedItem is TabItem { DataContext: DependentListViewModel { HasItems: false } })
            PanelTabs.SelectedIndex = 0;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        // An analysis may replace the diagram while the dialog is open.
        var diagram = _workspace.Diagram.Current!;
        if (_files.ChooseFileToSave("Save diagram", FilePathService.GetDiagramFilter(diagram),
            FilePathService.GetFileName(_workspace.Diagram.Name, diagram.FileExtension), diagram.FileExtension) is not { } path)
            return;

        if (await _workspace.Diagram.SaveAsync(diagram, path) is { } error)
            _messages.ShowError("Save diagram", $"The diagram could not be saved to \"{path}\": {error}");
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (ConfirmClose())
            CloseRequested?.Invoke();
    }

    #region Add tables to a perspective

    private void Add_Click(object sender, RoutedEventArgs e) => _workspace.Selection.Perspectives.Toggle(GetTable(sender));

    private static TableItemViewModel GetTable(object sender) => (TableItemViewModel)((FrameworkElement)sender).DataContext;

    private void Table_MouseDown(object sender, MouseButtonEventArgs e) => _pressedPoint = e.GetPosition(this);

    private void Table_MouseMove(object sender, MouseEventArgs e)
    {
        var distance = e.GetPosition(this) - _pressedPoint;
        var hasMoved = Math.Abs(distance.X) > SystemParameters.MinimumHorizontalDragDistance
            || Math.Abs(distance.Y) > SystemParameters.MinimumVerticalDragDistance;
        if (e.LeftButton == MouseButtonState.Pressed && hasMoved && GetTable(sender).CanAdd)
            Drag((FrameworkElement)sender, GetTable(sender));
    }

    private void DragFromDiagram(TableItemViewModel table)
    {
        // The user may have released the button in the meantime.
        if (Mouse.LeftButton == MouseButtonState.Pressed)
            Drag(Viewer, table);
    }

    // The table is an object of this application, so no other application can receive it.
    private void Drag(FrameworkElement source, TableItemViewModel table)
    {
        DragText.Text = table.Name;
        try
        {
            DragDrop.DoDragDrop(source, new DataObject(typeof(TableItemViewModel), table), DragDropEffects.Copy);
        }
        finally
        {
            DragLabel.Visibility = Visibility.Collapsed;
        }
    }

    private void Page_PreviewDragOver(object sender, DragEventArgs e)
    {
        if (!HasTable(e))
            return;

        var position = e.GetPosition(this);
        Canvas.SetLeft(DragLabel, position.X + 14);
        Canvas.SetTop(DragLabel, position.Y + 14);
        DragLabel.Visibility = Visibility.Visible;
    }

    // Only the perspective accepts a table.
    private void Page_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    private void PerspectivesTab_DragEnter(object sender, DragEventArgs e)
    {
        if (HasTable(e))
            PerspectivesTab.IsSelected = true;
    }

    private void Perspective_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = HasTable(e) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Perspective_Drop(object sender, DragEventArgs e)
    {
        if (HasTable(e))
            _workspace.Selection.Perspectives.Add((TableItemViewModel)e.Data.GetData(typeof(TableItemViewModel)));
        e.Handled = true;
    }

    private static bool HasTable(DragEventArgs e) => e.Data.GetDataPresent(typeof(TableItemViewModel));

    #endregion
}
