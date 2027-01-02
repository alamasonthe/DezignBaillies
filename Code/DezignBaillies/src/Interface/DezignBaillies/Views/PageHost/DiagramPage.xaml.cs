using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Sections;
using DezignBaillies.ViewModels.Workspace;

namespace DezignBaillies.Views.PageHost;

/// <summary>The diagram of a database, shown by the viewer of a module, with its own bar and its panels.</summary>
public sealed partial class DiagramPage : UserControl, IDisposable
{
    private WorkspaceViewModel _workspace;
    private IMessageDialog _messages;
    private IFileDialog _files;
    private Point _pressedPoint;

    public DiagramPage(WorkspaceViewModel workspace, IMessageDialog messages, IFileDialog files)
    {
        InitializeComponent();
        _messages = PerspectiveContent.Messages = messages;
        _files = files;
        _workspace = workspace;
        _workspace.DiagramFailed += ShowDiagramError;
        _workspace.TableDragged += DragFromDiagram;
        _workspace.Options.PropertyChanged += FitActionBar;
        _workspace.Selection.Perspectives.PropertyChanged += LimitPerspectives;
        _workspace.Panels.Sql.PropertyChanged += PlaceSqlPanel;
        DataContext = workspace;
        PlaceSqlPanel();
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
    private void Page_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        _workspace.Panels.TotalWidth = e.NewSize.Width - TablesSplitter.Width - SqlSplitter.Width;
        FitActionBar();
    }

    private void FitActionBar(object? sender, PropertyChangedEventArgs e) => FitActionBar();

    // The labels leave when they have no place on one row. Without any of them, the buttons continue on another row.
    private void FitActionBar()
    {
        foreach (var (hasOptionLabels, hasSaveLabel) in new[] { (true, true), (false, true), (false, false) })
        {
            TypesLabel.Visibility = FavoritesLabel.Visibility = PerspectiveLabel.Visibility = GetVisibility(hasOptionLabels);
            // A separator would stay alone at the end of a row when the buttons continue on another one.
            SaveLabel.Visibility = OptionsSeparator.Visibility = LayoutSeparator.Visibility = GetVisibility(hasSaveLabel);
            InvalidateMeasures(ActionBar);
            ActionBar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (ActionBar.DesiredSize.Width <= ActualWidth - Toolbar.Padding.Left - Toolbar.Padding.Right)
                break;
        }
        Toolbar.InvalidateMeasure();
    }

    // A hidden label changes the size of its button, but this one keeps its last measure until the next layout.
    private static void InvalidateMeasures(DependencyObject parent)
    {
        (parent as UIElement)?.InvalidateMeasure();
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
            InvalidateMeasures(VisualTreeHelper.GetChild(parent, index));
    }

    private static Visibility GetVisibility(bool isVisible) => isVisible ? Visibility.Visible : Visibility.Collapsed;

    private void PlaceSqlPanel(object? sender, PropertyChangedEventArgs e) => PlaceSqlPanel();

    // The enlarged panel covers the place of the diagram. The browser of the diagram covers every other control, so the diagram is then hidden.
    private void PlaceSqlPanel()
    {
        var isEnlarged = _workspace.Panels.Sql.IsEnlarged;
        Grid.SetColumn(SqlPanel, isEnlarged ? 2 : 4);
        Grid.SetColumnSpan(SqlPanel, isEnlarged ? 3 : 1);
        DiagramArea.Visibility = isEnlarged ? Visibility.Hidden : Visibility.Visible;
    }

    private void TablePanel_SizeChanged(object sender, SizeChangedEventArgs e) => LimitPerspectives();

    private void LimitPerspectives(object? sender, PropertyChangedEventArgs e) => LimitPerspectives();

    // In a low window, the objects keep a half of the height. An edited perspective needs a little more.
    private void LimitPerspectives()
    {
        var height = TablePanel.ActualHeight;
        PerspectiveContent.MaxHeight = _workspace.Selection.Perspectives.IsEditing ? Math.Max(height * 0.6, Math.Min(height, 230)) : height / 2;
    }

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
        _workspace.Options.PropertyChanged -= FitActionBar;
        _workspace.Selection.Perspectives.PropertyChanged -= LimitPerspectives;
        _workspace.Panels.Sql.PropertyChanged -= PlaceSqlPanel;
    }

    private void ShowDiagramError(string message) =>
        _messages.ShowError("Diagram", message);

    private void Columns_Click(object sender, RoutedEventArgs e)
    {
        ColumnsMenu.Items.Clear();
        foreach (var display in _workspace.Options.AvailableColumnDisplays)
        {
            var item = new MenuItem { Header = display.Name, Icon = display.IconName, IsCheckable = true, IsChecked = display.IsSelected, IsEnabled = display.IsAvailable };
            item.Click += (_, _) => _workspace.Options.ColumnDisplay = display;
            ColumnsMenu.Items.Add(item);
        }
        ColumnsMenu.PlacementTarget = ColumnsButton;
        ColumnsMenu.IsOpen = true;
    }

    private void EntireDatabase_Click(object sender, RoutedEventArgs e) => _workspace.Selection.Show(null);

    private void Object_Opened(ISectionRowViewModel row)
    {
        if (((ObjectRowViewModel)row).Item is TableItemViewModel table)
            _workspace.Selection.Show(table);
        else if (((ObjectRowViewModel)row).Item is DependentItemViewModel item)
            _workspace.Selection.ShowTables(item);
    }

    // One menu for all the rows, opened with the mouse or the keyboard. A heading or an object without data has none.
    private void Objects_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var row = e.OriginalSource is DependencyObject element ? (ObjectRowViewModel?)ObjectRows.GetRow(element) : null;
        e.Handled = row is not { HasData: true };
        ObjectMenu.DataContext = row?.Item;
    }

    // The keyboard goes to the list, then comes back to the same row.
    private void Users_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        ObjectRows.List!.SelectedRow = ObjectRows.GetRow((DependencyObject)sender);
        _workspace.Selection.Tables.ShowUsers(GetTable(sender));
        TableUsagesContent.FocusBack();
    }

    private void Users_Closed()
    {
        _workspace.Selection.Tables.HideUsers();
        UpdateLayout();
        ObjectRows.FocusSelectedRow();
    }

    private void Dependent_Opened(DependentItemViewModel item) => _workspace.Selection.ShowTables(item);

    private void Data_Click(object sender, RoutedEventArgs e) => _workspace.ShowData((AddableItemViewModel)((FrameworkElement)sender).DataContext);

    private void Dependent_Toggled(DependentItemViewModel item) => _workspace.Selection.Perspectives.Toggle(item);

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

    #region Add tables to a perspective

    // This click does not open the object.
    private void Add_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        _workspace.Selection.Perspectives.Toggle((AddableItemViewModel)((FrameworkElement)sender).DataContext);
    }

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
