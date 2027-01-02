using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DesignSystem.Icons;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Databases;
using DezignBaillies.ViewModels.Workspace;
using DezignBaillies.Views.Controls;
using DezignBaillies.Views.DialogHost;
using DezignBaillies.Views.PageHost;
using TestSupport;
using Xunit;
using static Unit.PageElements;

namespace Unit;

internal static class DatabasePageChecks
{
    internal static async Task CheckAsync()
    {
        var factory = new EntityFactory();
        var structure = new TaskCompletionSource<IDatabaseStructure>();
        var contents = new DiagramContentServiceStub();
        var structures = new DatabaseStructureServiceStub { Analysis = () => structure.Task, Saved = SampleStructures.CreateStructure("Orders", "Customers") };
        using var analysis = new AnalysisService(structures, new StatusService());
        var viewer = new ViewerStub();
        var diagrams = new DatabaseDiagramServiceStub { Viewer = viewer };
        await CheckDisplaySettingsAsync();
        var workspace = new WorkspaceSetup { Structures = structures, Diagrams = diagrams, Contents = contents }
            .Create(factory.CreateDatabase(1, "Sales", null, null, null), false, analysis);
        var database = new DatabasePage(workspace, new MessageDialog(), new FileDialog());
        var window = new Window { Content = database, Width = 1300, Height = 700, ShowInTaskbar = false, ShowActivated = false };
        window.Show();
        var page = database.Diagram;
        await Dispatcher.Yield(DispatcherPriority.Background);
        Assert.Contains("Select Structure", Find<TextBlock>(page, "Message").Text);

        var button = Find<Button>(database, "AnalyzeButton");
        Assert.Equal(("Structure", "Structure not read yet"), (button.Content, Find<TextBlock>(database, "AnalysisText").Text));
        var save = Find<Button>(page, "SaveButton");
        var panel = Find<Border>(page, "TablePanel");
        Assert.Equal(Visibility.Collapsed, panel.Visibility);
        Assert.True(button.IsEnabled);
        Assert.False(save.IsEnabled);
        var (horizontal, vertical) = (Find<RadioButton>(page, "HorizontalButton"), Find<RadioButton>(page, "VerticalButton"));
        var types = Find<ToggleButton>(page, "TypesButton");
        Assert.Equal((false, false, false), (horizontal.IsEnabled, vertical.IsEnabled, types.IsEnabled));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal((false, "Reading the structure..."), (button.IsEnabled, Find<TextBlock>(database, "AnalysisText").Text));
        structure.SetResult(factory.CreateDatabaseStructure([], [], [], []));
        while (!button.IsEnabled || workspace.Diagram.Viewer is null)
            await Dispatcher.Yield(DispatcherPriority.Background);
        Assert.Same(viewer, Find<ContentPresenter>(page, "Viewer").Content);
        Assert.Equal("", Find<TextBlock>(page, "Message").Text);
        Assert.Equal((true, "Structure"), (save.IsEnabled, button.Content));

        Assert.Equal(Visibility.Visible, panel.Visibility);
        page.UpdateLayout();
        var rows = Find<SectionList>(page, "ObjectRows");
        Assert.Equal("Customers, Orders", GetShownNames(rows));
        Click(GetButton(rows, "Customers"));
        Assert.Equal("Customers", Assert.Single(contents.Explored));
        Assert.Equal((true, true, false, true), (horizontal.IsEnabled, horizontal.IsChecked, vertical.IsChecked, types.IsChecked));
        vertical.IsChecked = true;
        Assert.Equal((false, DiagramLayoutEnum.Vertical), (horizontal.IsChecked, workspace.Options.Layout));
        CheckActionBar(window, page);
        types.IsChecked = false;
        Assert.Equal((DiagramLayoutEnum.Vertical, false), (diagrams.RequestedOptions[^1].Layout, diagrams.RequestedOptions[^1].ShowTypes));
        CheckColumns(page, workspace, contents);
        Assert.Equal("0 tables", Find<TextBlock>(page, "TableCount").Text);
        Assert.False(workspace.Selection.IsEntireDatabase);
        Find<RadioButton>(page, "EntireDatabaseButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(workspace.Selection.IsEntireDatabase);
        Assert.Equal("2 tables", Find<TextBlock>(page, "TableCount").Text);

        Find<SearchField>(page, "SearchBox").Text = "unknown";
        page.UpdateLayout();
        Assert.Equal(("", Visibility.Visible), (GetShownNames(rows), Find<TextBlock>(page, "NoMatch").Visibility));
        Find<SearchField>(page, "SearchBox").Text = "";

        await CheckPerspectivesAsync(page, workspace);
        await CheckViewsProceduresAndFunctionsAsync(page, workspace, contents, structures);
        await FirstRowsChecks.CheckAsync();
        await CheckDocumentationAsync(database, workspace);
        viewer.DisposeCount = 0;
        database.Dispose();
        database.Dispose();
        Assert.Equal(1, viewer.DisposeCount);
        window.Close();
    }

    // The sheets replace the diagram, which is the same one again when the user returns to it.
    private static async Task CheckDocumentationAsync(DatabasePage database, WorkspaceViewModel workspace)
    {
        var tools = Find<TabControl>(database, "Tools");
        var viewer = workspace.Diagram.Viewer;
        tools.SelectedItem = Find<TabItem>(database, "DocumentationTab");
        await Dispatcher.Yield(DispatcherPriority.Background);
        var page = database.Documentation;
        Assert.Equal(("", true, false), (Find<TextBlock>(page, "Message").Text, Find<DockPanel>(page, "Overview").IsVisible, Find<ScrollViewer>(page, "SheetScroll").IsVisible));
        Assert.Contains("ExportButton", ClickChecks.CheckButtons(page));

        var name = workspace.Documentation.Documentation!.Chapters[0].Sheets[0].Name;
        Click(GetButton(Find<SectionList>(page, "ObjectRows"), name));
        page.UpdateLayout();
        Assert.Equal((name, false, true), (Find<TextBlock>(page, "SheetName").Text, Find<DockPanel>(page, "Overview").IsVisible, Find<ScrollViewer>(page, "SheetScroll").IsVisible));
        ClickChecks.CheckButtons(page);

        workspace.Documentation.Take(SampleStructures.CreateChain());
        workspace.Documentation.Show(workspace.Documentation.Documentation.Chapters.SelectMany(chapter => chapter.Sheets).First(sheet => sheet.LinkLists.Count > 0));
        page.UpdateLayout();
        var link = FindAll<Button>(Find<ItemsControl>(page, "LinkLists")).First();
        var target = AutomationProperties.GetName(link);
        Click(link);
        page.UpdateLayout();
        Assert.Equal(target, Find<TextBlock>(page, "SheetName").Text);
        Find<RadioButton>(page, "OverviewButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(workspace.Documentation.IsOverviewShown);

        tools.SelectedItem = Find<TabItem>(database, "DiagramTab");
        await Dispatcher.Yield(DispatcherPriority.Background);
        Assert.Same(viewer, workspace.Diagram.Viewer);
        Assert.True(database.Diagram.IsVisible);
    }

    private static void CheckColumns(DiagramPage page, WorkspaceViewModel workspace, DiagramContentServiceStub contents)
    {
        var (button, text) = (Find<Button>(page, "ColumnsButton"), Find<TextBlock>(page, "ColumnsText"));
        var types = Find<ToggleButton>(page, "TypesButton");
        Assert.Equal((true, "Columns: All columns", true), (button.IsEnabled, text.Text, types.IsEnabled));

        workspace.Options.ColumnDisplay = workspace.Options.AvailableColumnDisplays[1];
        Assert.Equal(("Columns: Keys only", "Columns: Keys only", true), (text.Text, AutomationProperties.GetName(button), types.IsEnabled));
        Assert.Equal(DiagramColumnDisplayEnum.Keys, contents.RequestedColumns[^1]);

        workspace.Options.ColumnDisplay = workspace.Options.AvailableColumnDisplays[^1];
        Assert.Equal(DiagramColumnDisplayEnum.None, contents.RequestedColumns[^1]);

        // The types have no place, but their choice stays.
        Assert.Equal((false, false), (types.IsEnabled, types.IsChecked));
        workspace.Options.ColumnDisplay = workspace.Options.AvailableColumnDisplays[0];
        Assert.Equal((true, false), (types.IsEnabled, types.IsChecked));
        Assert.All(workspace.Options.AvailableColumnDisplays, item => Assert.NotNull(new IconService().FindIcon(item.IconName)));
    }

    // Without its label, a button keeps its icon, its tooltip and its accessible name.
    private static void CheckActionBar(Window window, DiagramPage page)
    {
        var buttons = new[] { "TablesPanelButton", "SqlPanelButton", "SaveButton", "TypesButton", "FavoritesButton", "PerspectiveFavoritesButton", "HorizontalButton", "VerticalButton" }
            .Select(name => Assert.IsAssignableFrom<ButtonBase>(page.FindName(name))).ToList();
        Assert.All(buttons, button => Assert.NotEmpty(Assert.IsType<string>(button.ToolTip)));
        Assert.All(buttons, button => Assert.NotEmpty(AutomationProperties.GetName(button)));
        string GetLabels(int width)
        {
            window.Width = width;
            window.UpdateLayout();
            Assert.True(Find<TextBlock>(page, "ColumnsText").IsVisible);
            return string.Join(' ', Find<DockPanel>(page, "ActionBar").Children.OfType<FrameworkElement>().SelectMany(FindTexts).Where(text => text.IsVisible).Select(text => text.Text));
        }
        Assert.Equal("Save Entire database Columns: All columns Types Favorites Perspective", GetLabels(1300));
        Assert.Equal("Save Entire database Columns: All columns", GetLabels(830));
        Assert.Equal("Entire database Columns: All columns", GetLabels(480));
        Assert.True(Find<Border>(page, "Toolbar").ActualHeight > 60);
        window.Width = 1300;
        window.UpdateLayout();
        Assert.Equal(44, Find<Border>(page, "Toolbar").ActualHeight);

        // The number of tables never stops the mouse.
        Assert.False(Find<TextBlock>(page, "TableCount").IsHitTestVisible);
    }

    private static IEnumerable<TextBlock> FindTexts(DependencyObject parent) => FindAll<TextBlock>(parent);

    private static async Task CheckViewsProceduresAndFunctionsAsync(DiagramPage page, WorkspaceViewModel workspace, DiagramContentServiceStub contents,
        DatabaseStructureServiceStub structures)
    {
        workspace.Selection.Show(null);
        structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        await workspace.GetStructureAsync();
        await Dispatcher.Yield(DispatcherPriority.Background);
        page.UpdateLayout();

        // One kind is open, and the headings of the others stay below.
        var list = Find<SectionList>(page, "ObjectRows");
        var below = Find<ListBox>(list, "HeadingsBelow");
        Assert.Equal(("Table1, Table2, Table3, Table4, Table5", 3), (GetShownNames(list), below.Items.Count));
        Click(GetButton(list, "Views"));
        page.UpdateLayout();
        Assert.Equal(("Constant, Names, Old, Totals", 2), (GetShownNames(list), below.Items.Count));
        Assert.Equal(Visibility.Visible, Find<TextBlock>(page, "ObjectNotice").Visibility);
        var constant = GetButton(list, "Constant");
        Assert.Equal((true, "This view uses no table of this database."), (constant.Opacity < 1, constant.ToolTip));

        // A search opens every kind, then the same one is open again.
        var search = Find<SearchField>(page, "SearchBox");
        search.Text = "t";
        page.UpdateLayout();
        Assert.Equal("Table1, Table2, Table3, Table4, Table5, Constant, Totals, Import, GetTotal, Twice", GetShownNames(list));
        search.Text = "";
        page.UpdateLayout();
        Assert.Equal("Constant, Names, Old, Totals", GetShownNames(list));

        var totals = GetButton(list, "Totals");
        Click(totals);
        Assert.Equal("Table1 Table4", contents.Explored[^1]);
        var add = (Button)((DockPanel)totals.Parent).Children[0];
        Assert.Equal(Visibility.Collapsed, add.Visibility);
        workspace.Selection.Perspectives.Start();
        Assert.Equal("Add Totals to the perspective", AutomationProperties.GetName(add));
        Click(add);
        Assert.Equal(("Remove Totals from the perspective", 2), (AutomationProperties.GetName(add), workspace.Selection.Perspectives.Tables.Count));
        workspace.Selection.Perspectives.Name = "Totals";
        page.UpdateLayout();
        var buttons = ClickChecks.CheckButtons((FrameworkElement)Window.GetWindow(page).Content);
        Assert.All(new[] { "BackButton", "AnalyzeButton", "EntireDatabaseButton", "ColumnsButton", "TypesButton", "HorizontalButton", "VerticalButton", "SaveButton", "SqlPanelButton",
            "TablesPanelButton", "EnlargeButton", "WholeHeading", "SavePerspectiveButton", "CancelButton" }, name => Assert.Contains(name, buttons));
        workspace.Selection.Perspectives.Cancel();

        CheckTableUsages(page, workspace, contents);
        CheckPanels(page, workspace);
        Click(GetButton(list, "Procedures"));
        page.UpdateLayout();
        Assert.Equal(Visibility.Collapsed, Find<TextBlock>(page, "ObjectNotice").Visibility);
        Click(GetButton(list, "Import"));
        Assert.Equal("Table1 Table2 Table4 Table5", string.Join(' ', contents.Explored[^1].Split(' ').Order()));
        Click(GetButton(list, "Functions"));
        page.UpdateLayout();
        Click(GetButton(list, "GetTotal"));
        Assert.Equal("Table3", contents.Explored[^1]);

        // The kinds leave with their last object.
        structures.Saved = SampleStructures.CreateStructure("Orders");
        workspace.Selection.Show(null);
        await workspace.GetStructureAsync();
        await Dispatcher.Yield(DispatcherPriority.Background);
        page.UpdateLayout();
        Assert.Equal(("Orders", 0), (GetShownNames(list), below.Items.Count));
    }

    private static void CheckPanels(DiagramPage page, WorkspaceViewModel workspace)
    {
        var item = workspace.Selection.Views.Items.First(view => view.Name == "Totals");
        item.Source.Definition = "CREATE VIEW Totals AS\r\n\tSELECT 1";
        workspace.Selection.Show(null);
        page.UpdateLayout();
        var button = Find<ToggleButton>(page, "SqlPanelButton");
        var panel = Find<Border>(page, "SqlPanel");
        Assert.Equal((false, Visibility.Collapsed), (button.IsEnabled, panel.Visibility));
        workspace.Selection.ShowTables(item);
        page.UpdateLayout();
        Assert.Equal((true, Visibility.Visible, "Hide the SQL and data panel"), (button.IsEnabled, panel.Visibility, AutomationProperties.GetName(button)));
        Assert.Equal((264, 300), (Find<Border>(page, "TablePanel").ActualWidth, panel.ActualWidth));
        var content = Find<SqlPanel>(page, "SqlContent");
        Assert.Equal("Totals", Find<TextBlock>(content, "Title").Text);
        var viewer = Find<TextViewer>(content, "Viewer");
        var editor = Find<ICSharpCode.AvalonEdit.TextEditor>(viewer, "Editor");
        Assert.Equal((item.Source.Definition, true, true, 2), (editor.Text, editor.IsReadOnly, editor.ShowLineNumbers, editor.LineCount));
        Assert.Equal("SQL of the view Totals", AutomationProperties.GetName(editor.TextArea));

        // The colors are those of the current theme.
        var word = editor.TextArea.TextView.VisualLines[0].Elements[0];
        Assert.Equal((6, Application.Current.FindResource("App.CodeKeyword")), (word.DocumentLength, word.TextRunProperties.ForegroundBrush));

        editor.Select(0, 11);
        Assert.Equal("CREATE VIEW", editor.SelectedText);
        Assert.Equal((true, true), (ApplicationCommands.Copy.CanExecute(null, editor.TextArea), ApplicationCommands.SelectAll.CanExecute(null, editor.TextArea)));
        editor.TextArea.PerformTextInput("x");
        Assert.Equal(item.Source.Definition, editor.Text);

        // The width follows the splitter, and comes back with the panel.
        Find<Grid>(page, "PanelGrid").ColumnDefinitions[4].Width = new GridLength(250);
        Assert.Equal(250, workspace.Panels.Sql.Width);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        page.UpdateLayout();
        Assert.Equal((Visibility.Collapsed, "Show the SQL and data panel"), (panel.Visibility, AutomationProperties.GetName(button)));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        page.UpdateLayout();
        Assert.Equal((Visibility.Visible, 250), (panel.Visibility, panel.ActualWidth));
        Find<Button>(page, "TablesPanelButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        page.UpdateLayout();
        Assert.Equal(Visibility.Collapsed, Find<Border>(page, "TablePanel").Visibility);
        Find<Button>(page, "TablesPanelButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        page.UpdateLayout();

        // A narrow window shows one panel, and the diagram keeps its place.
        var window = Window.GetWindow(page);
        window.Width = 490;
        window.UpdateLayout();
        Assert.Equal((Visibility.Visible, Visibility.Collapsed), (Find<Border>(page, "TablePanel").Visibility, panel.Visibility));
        Assert.InRange(Find<ContentPresenter>(page, "Viewer").ActualWidth, 195, 225);
        window.Width = 1300;
        window.UpdateLayout();
        Assert.Equal((Visibility.Visible, Visibility.Visible), (Find<Border>(page, "TablePanel").Visibility, panel.Visibility));

        // Without SQL text, only the reason is shown.
        workspace.Selection.ShowTables(workspace.Selection.Views.Items.First(view => view.Name == "Names"));
        page.UpdateLayout();
        Assert.Equal(("The SQL text of this view cannot be read.", Visibility.Collapsed), (Find<TextBlock>(content, "Notice").Text, viewer.Visibility));
    }

    private static void CheckTableUsages(DiagramPage page, WorkspaceViewModel workspace, DiagramContentServiceStub contents)
    {
        var tables = Find<SectionList>(page, "ObjectRows");
        Click(GetButton(tables, "Tables"));
        page.UpdateLayout();
        var place = (DockPanel)GetButton(tables, "Table4").Parent;
        var (add, button) = ((Button)place.Children[0], (Button)place.Children[1]);
        Assert.Equal((Visibility.Visible, 3, "Used by 3 objects"), (button.Visibility, button.Content, AutomationProperties.GetName(button)));

        // The button that adds the table takes this place during the edition of a perspective.
        workspace.Selection.Perspectives.Start();
        Assert.Equal((Visibility.Collapsed, Visibility.Visible), (button.Visibility, add.Visibility));
        workspace.Selection.Perspectives.Cancel();

        var panel = Find<TableUsagesPanel>(page, "TableUsagesContent");
        Assert.Equal(Visibility.Collapsed, panel.Visibility);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        page.UpdateLayout();
        Assert.Equal((Visibility.Visible, "Used by Table4"), (panel.Visibility, Find<TextBlock>(panel, "Title").Text));
        Assert.StartsWith("The tables used by 1 object", Find<TextBlock>(panel, "Notice").Text);
        var list = Find<ItemsControl>(panel, "List");
        Assert.Equal("Views", ((TextBlock)VisualTreeHelper.GetChild(list.ItemContainerGenerator.ContainerFromIndex(0), 0)).Text);
        var row = (Button)((DockPanel)VisualTreeHelper.GetChild(list.ItemContainerGenerator.ContainerFromIndex(2), 0)).Children[1];
        Assert.Equal("Totals, through Names", AutomationProperties.GetName(row));
        row.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("Table1 Table4", contents.Explored[^1]);
        Assert.Equal(Visibility.Visible, panel.Visibility);

        Find<Button>(panel, "BackButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal((Visibility.Collapsed, "Table4"), (panel.Visibility, workspace.Selection.Objects.SelectedRow?.Name));
    }

    // The application adds the choice below the page of the module.
    private static async Task CheckDisplaySettingsAsync()
    {
        var repository = new DisplayModelRepositoryStub();
        var sales = repository.Add(1, "Sales");
        repository.Add(2, "Archives");
        var settings = new DisplaySettingsViewModel(repository.CreateService());
        await settings.LoadAsync("test", sales);
        var panel = new DisplaySettingsPanel(settings);
        var dialog = new ModalDialog("Edit connection", new TextBlock()) { Footer = panel };
        Assert.Same(panel, dialog.Footer);
        dialog.Footer = null;

        panel.Measure(new Size(560, 300));
        panel.Arrange(new Rect(0, 0, 560, 300));
        await Dispatcher.Yield(DispatcherPriority.Background);
        var box = (ComboBox)panel.FindName("SourceBox");
        Assert.Equal((2, "Its own"), (box.Items.Count, box.SelectedItem?.ToString()));
        box.SelectedIndex = 1;
        Assert.Equal("Same as Archives", settings.Selected?.Name);
    }

    private static async Task CheckPerspectivesAsync(DiagramPage page, WorkspaceViewModel workspace)
    {
        var perspectives = workspace.Selection.Perspectives;
        var panel = Find<PerspectivePanel>(page, "PerspectiveContent");
        page.UpdateLayout();
        Assert.Equal(("My perspectives", "No perspectives yet."), (Find<ContentControl>(panel, "Title").Content, Find<TextBlock>(panel, "ListMessage").Text));
        Click(Find<Button>(panel, "NewButton"));
        Assert.True(perspectives.IsEditing);
        page.UpdateLayout();
        var (save, message, name) = (Find<Button>(panel, "SavePerspectiveButton"), Find<TextBlock>(panel, "Message"), Find<TextBox>(panel, "NameBox"));
        Assert.Equal((false, "Enter a name."), (save.IsEnabled, message.Text));
        name.Text = "Billing";
        Assert.Equal((false, "Add at least one table."), (save.IsEnabled, message.Text));

        // The list stays above the edited perspective, so its rows add their tables, and the check mark removes them.
        var row = (DockPanel)GetButton(Find<SectionList>(page, "ObjectRows"), "Customers").Parent;
        var add = (Button)row.Children[0];
        Assert.Equal(Visibility.Visible, add.Visibility);
        Click(add);
        Assert.Equal(("ic_fluent_checkmark_20_regular", "New perspective (1)"), (add.Content, Find<ContentControl>(panel, "Title").Content));
        Assert.StartsWith("Remove ", AutomationProperties.GetName(add));
        Click(add);
        Assert.Equal("ic_fluent_add_20_regular", add.Content);
        Assert.StartsWith("Add ", AutomationProperties.GetName(add));

        // A row can also be dropped on the block.
        var data = new DataObject(typeof(TableItemViewModel), workspace.Selection.Tables.Items[0]);
        var drop = (DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs), BindingFlags.Instance | BindingFlags.NonPublic, null,
            [data, DragDropKeyStates.None, DragDropEffects.Copy, panel, new Point(20, 20)], null)!;
        drop.RoutedEvent = DragDrop.DropEvent;
        Find<ItemsControl>(panel, "ChosenTables").RaiseEvent(drop);
        Assert.Equal("Customers", Assert.Single(perspectives.Tables).Name);
        Assert.Equal((true, ""), (save.IsEnabled, message.Text));
        Click(save);
        while (perspectives.IsEditing)
            await Dispatcher.Yield(DispatcherPriority.Background);
        Assert.True(page.ConfirmClose());

        // The pen opens the same editor, already filled.
        page.UpdateLayout();
        var saved = Find<ItemsControl>(panel, "PerspectiveList");
        var buttons = FindAll<Button>(saved).ToList();
        Assert.Equal(["Delete the perspective Billing", "Edit the perspective Billing", "Billing"],
            buttons.Select(button => AutomationProperties.GetName(button) is { Length: > 0 } text ? text : button.Content));
        Assert.Contains("1", FindTexts(saved).Select(text => text.Text));
        ClickChecks.CheckButtons(panel);
        Click(buttons[1]);
        Assert.Equal(("Billing", 1), (name.Text, Find<ItemsControl>(panel, "ChosenTables").Items.Count));
        Assert.True(page.ConfirmClose());
        perspectives.Cancel();
    }

    private static void Click(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));

    // The name of an object or of a kind of objects.
    private static Button GetButton(SectionList list, string name) =>
        FindAll<Button>(list).First(button => button.IsVisible && button.Content as string == name);

    private static string GetShownNames(SectionList list) =>
        string.Join(", ", FindAll<Button>(list).Where(button => button.IsVisible && button.DataContext is AddableItemViewModel item && item.Name == button.Content as string).Select(button => button.Content));

    private static IEnumerable<T> FindAll<T>(DependencyObject parent) where T : DependencyObject => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent))
        .Select(index => VisualTreeHelper.GetChild(parent, index))
        .SelectMany(child => child is T found ? FindAll<T>(child).Prepend(found) : FindAll<T>(child));
}
