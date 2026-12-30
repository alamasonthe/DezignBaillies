using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DezignBaillies.Services;
using DezignBaillies.ViewModels;
using DezignBaillies.ViewModels.Databases;
using DezignBaillies.ViewModels.Workspace;
using DezignBaillies.Application;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Theming;
using DezignBaillies.Theming.Services;
using DezignBaillies.Views.Controls;
using DezignBaillies.Views.DialogHost;
using DezignBaillies.Views.PageHost;
using DesignSystem.Icons;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Unit;

// WPF allows one application per process, so ThemingTests runs these checks in its own thread.
internal static class WelcomePageChecks
{
    internal static async Task CheckAsync()
    {
        var databases = new DatabaseListViewModelTests.DatabasesStub();
        using var analysis = new AnalysisService(new AnalysisServiceTests.StructuresStub { Analysis = () => throw new NotSupportedException() }, new StatusService());
        var page = new WelcomePage
        {
            SavedDatabases = CreateSavedDatabases(databases, analysis, new DiagramServiceTests.DiagramsStub())
        };
        page.SavedDatabases.ListChanged += page.RefreshAsync;
        var preparation = new TaskCompletionSource<string?>();
        var loading = page.LoadAsync(preparation.Task);
        CheckPanels(page, null);

        preparation.SetResult(null);
        await loading;
        CheckPanels(page, "EmptyPanel");

        databases.Add("Sales", "sqlite");
        databases.Add("Archives", "sqlite");
        await page.LoadAsync(page.SavedDatabases.Databases.PrepareStorageAsync());
        CheckPanels(page, "ListPanel");
        CheckList(page, "Archives", "Sales");
        await CheckDiagramAsync(page, databases);

        // Only the last databases are here. The button leads to the others.
        var all = Find<Button>(page, "AllButton");
        Assert.Equal(Visibility.Collapsed, all.Visibility);
        foreach (var name in new[] { "A", "B", "C", "D" })
            databases.Add(name, "sqlite");
        await page.RefreshAsync();
        CheckList(page, "Archives", "Sales", "D", "C", "B");
        Assert.Equal((Visibility.Visible, "All databases (6)"), (all.Visibility, all.Content));
        var requests = 0;
        page.AllRequested += () => requests++;
        all.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(1, requests);
        CheckDatabasesPanel((await page.SavedDatabases.GetDatabasesAsync()).Databases);
        await CheckAnalysisInPanelAsync(databases);

        databases.StorageError = "The database is locked.";
        await page.LoadAsync(page.SavedDatabases.Databases.PrepareStorageAsync());
        CheckPanels(page, "ErrorPanel");
        Assert.Equal("The database is locked.", Find<TextBlock>(page, "StorageError").Text);
    }

    private static SavedDatabasesViewModel CreateSavedDatabases(DatabaseListViewModelTests.DatabasesStub databases, AnalysisService analysis, DiagramServiceTests.DiagramsStub diagrams)
    {
        var displayModels = new DisplaySettingsViewModelTests.RepositoryStub().CreateService();
        var status = new StatusService();
        var services = new ServiceCollection()
            .AddSingleton(analysis)
            .AddSingleton(status)
            .AddSingleton(new DiagramService(new DiagramServiceTests.ExplorationStub(), diagrams, new DiagramServiceTests.StorageStub(), new DiagramServiceTests.FavoritesStub(), status))
            .AddSingleton<IPerspectiveService>(new PerspectivesViewModelTests.ServiceStub(new PerspectivesViewModelTests.RepositoryStub()))
            .AddSingleton<IDisplayModelService>(displayModels)
            .BuildServiceProvider();
        var dialogs = new WindowDialogs();
        return new SavedDatabasesViewModel(new DatabaseListViewModel(databases, displayModels, new FeatureCatalog(), TimeProvider.System, analysis), new ConnectionsService(new FeatureCatalog(), null!),
            new DatabasesService(databases, databases), analysis, dialogs, dialogs,
            new ViewModelFactory(services, new PanelsViewModel(), new SyntaxServiceStub()));
    }

    private static async Task CheckDiagramAsync(WelcomePage page, DatabaseListViewModelTests.DatabasesStub databases)
    {
        databases.TableCounts = new Dictionary<int, int> { [1] = 3 };
        var diagrams = new DiagramServiceTests.DiagramsStub();
        using var analysis = new AnalysisService(new AnalysisServiceTests.StructuresStub { Analysis = () => throw new NotSupportedException() }, new StatusService());
        page.SavedDatabases = CreateSavedDatabases(databases, analysis, diagrams);
        page.SavedDatabases.ListChanged += page.RefreshAsync;
        WorkspaceViewModel? opened = null;
        page.SavedDatabases.Opened += workspace => opened = workspace;
        await page.LoadAsync(page.SavedDatabases.Databases.PrepareStorageAsync());
        page.Measure(new Size(800, 600));
        page.Arrange(new Rect(0, 0, 800, 600));
        page.UpdateLayout();

        var list = Find<ItemsControl>(Find<DatabaseList>(page, "RecentList"), "Rows");
        // Each opening renews the list.
        IList<Button> GetRows()
        {
            page.UpdateLayout();
            return list.Items.Cast<object>()
                .Select(item => (ContentPresenter)list.ItemContainerGenerator.ContainerFromItem(item))
                .Select(container => Assert.IsType<Border>(VisualTreeHelper.GetChild(container, 0)))
                .Select(border => Assert.IsType<Button>(((Grid)border.Child).Children[0]))
                .ToList();
        }

        // The analyzed database is now the first one.
        CheckList(page, "Sales", "Archives");
        Assert.Equal("sqlite  ·  3 tables", AutomationProperties.GetHelpText(GetRows()[0]));

        GetRows()[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Single(diagrams.Requested);
        Assert.Equal(("Sales", diagrams.Viewer), (opened!.Name, opened.Viewer));
        Assert.IsType<SqlHighlightingTests.SyntaxStub>(opened.SqlSyntax);

        // Only one database opens at a time. The opening is saved in the background.
        GetRows()[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("Sales", opened.Name);
        while (databases.Databases[0].LastOpenedAt is null)
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        GetRows()[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(("Archives", null), (opened.Name, opened.Viewer));
        Assert.Single(diagrams.Requested);
        while (databases.Databases[1].LastOpenedAt is null)
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        databases.TableCounts = new Dictionary<int, int>();
    }

    internal static async Task CheckWorkspaceAsync()
    {
        var factory = new EntityFactory();
        var structure = new TaskCompletionSource<IDatabaseStructure>();
        using var analysis = new AnalysisService(new AnalysisServiceTests.StructuresStub { Analysis = () => structure.Task }, new StatusService());
        var viewer = new WorkspaceViewModelTests.ViewerStub();
        var diagrams = new DiagramServiceTests.DiagramsStub { Viewer = viewer };
        var exploration = new DiagramServiceTests.ExplorationStub { Structure = WorkspaceViewModelTests.CreateStructure("Orders", "Customers") };
        await CheckDisplaySettingsAsync();
        var workspace = new WorkspaceViewModel(factory.CreateDatabase(1, "Sales", null, null, null, factory.CreateDatabaseStructure([])),
            false, analysis, new DiagramService(exploration, diagrams, new DiagramServiceTests.StorageStub(), new DiagramServiceTests.FavoritesStub(), new StatusService()),
            new PerspectivesViewModelTests.ServiceStub(new PerspectivesViewModelTests.RepositoryStub()), new DisplaySettingsViewModelTests.RepositoryStub().CreateService(), new StatusService())
        {
            SqlSyntax = new SqlHighlightingTests.SyntaxStub()
        };
        var page = new WorkspacePage(workspace, new WindowDialogs());
        page.Measure(new Size(800, 600));
        page.Arrange(new Rect(0, 0, 800, 600));
        await Dispatcher.Yield(DispatcherPriority.Background);
        Assert.Equal("Sales", workspace.Title);
        Assert.Contains("Select Analyze", Find<TextBlock>(page, "Message").Text);

        var button = Find<Button>(page, "AnalyzeButton");
        var save = Find<Button>(page, "SaveButton");
        var panel = Find<Border>(page, "TablePanel");
        Assert.Equal(Visibility.Collapsed, panel.Visibility);
        Assert.True(button.IsEnabled);
        Assert.False(save.IsEnabled);
        var layout = Find<Button>(page, "LayoutButton");
        var types = Find<ToggleButton>(page, "TypesButton");
        Assert.Equal((false, false), (layout.IsEnabled, types.IsEnabled));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.False(button.IsEnabled);
        structure.SetResult(factory.CreateDatabaseStructure([]));
        while (!button.IsEnabled || workspace.Viewer is null)
            await Dispatcher.Yield(DispatcherPriority.Background);
        Assert.Same(viewer, Find<ContentPresenter>(page, "Viewer").Content);
        Assert.Equal("", Find<TextBlock>(page, "Message").Text);
        Assert.True(save.IsEnabled);

        Assert.Equal(Visibility.Visible, panel.Visibility);
        page.UpdateLayout();
        var list = Find<ItemsControl>(page, "TableList");
        var row = (Button)GetFirstRow(list).Children[2];
        Assert.Equal("Customers", row.Content);
        row.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("Customers", Assert.Single(exploration.Explored));
        Assert.Equal((true, "Horizontal layout. Switch to vertical.", true), (layout.IsEnabled, layout.ToolTip, types.IsChecked));
        var horizontalIcon = layout.Content;
        layout.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("Vertical layout. Switch to horizontal.", layout.ToolTip);
        Assert.NotEqual(horizontalIcon, layout.Content);
        CheckActionBar(page, [horizontalIcon, .. workspace.AvailableColumnDisplays.Select(item => item.IconName)]);
        types.IsChecked = false;
        Assert.Equal((DiagramLayoutEnum.Vertical, false), (diagrams.RequestedOptions[^1].Layout, diagrams.RequestedOptions[^1].ShowTypes));
        CheckFields(page, workspace, exploration);
        Assert.Equal("0 tables", Find<TextBlock>(page, "TableCount").Text);
        Assert.False(workspace.IsEntireDatabase);
        Find<Button>(page, "EntireDatabaseButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(workspace.IsEntireDatabase);
        Assert.Equal("2 tables", Find<TextBlock>(page, "TableCount").Text);
        Assert.Equal("Sales (2)", workspace.Title);

        Find<SearchField>(page, "SearchBox").Text = "unknown";
        Assert.Equal((0, Visibility.Visible), (list.Items.Count, Find<TextBlock>(page, "NoMatch").Visibility));

        await CheckPerspectivesAsync(page, workspace);
        await CheckViewsProceduresAndFunctionsAsync(page, workspace, exploration);
        viewer.DisposeCount = 0;
        page.Dispose();
        page.Dispose();
        Assert.Equal(1, viewer.DisposeCount);
    }

    private static void CheckFields(WorkspacePage page, WorkspaceViewModel workspace, DiagramServiceTests.ExplorationStub exploration)
    {
        var button = Find<Button>(page, "FieldsButton");
        var types = Find<ToggleButton>(page, "TypesButton");
        Assert.Equal((true, "All fields. Choose the fields to show.", true), (button.IsEnabled, button.ToolTip, types.IsEnabled));

        workspace.ColumnDisplay = workspace.AvailableColumnDisplays[1];
        Assert.Equal(("Keys only. Choose the fields to show.", "ic_fluent_key_20_regular", true), (button.ToolTip, button.Content, types.IsEnabled));
        Assert.Equal(ColumnDisplayEnum.Keys, exploration.RequestedColumns[^1]);

        workspace.ColumnDisplay = workspace.AvailableColumnDisplays[^1];
        Assert.Equal(("No fields. Choose the fields to show.", workspace.AvailableColumnDisplays[^1].IconName), (button.ToolTip, button.Content));
        Assert.Equal(ColumnDisplayEnum.None, exploration.RequestedColumns[^1]);

        // The types have no place, but their choice stays.
        Assert.Equal((false, false), (types.IsEnabled, types.IsChecked));
        workspace.ColumnDisplay = workspace.AvailableColumnDisplays[0];
        Assert.Equal((true, false), (types.IsEnabled, types.IsChecked));
    }

    // The buttons show only an icon, so its name must exist and the text is in the tooltip and the accessible name.
    private static void CheckActionBar(WorkspacePage page, IList<object> otherIcons)
    {
        var icons = new IconService();
        var buttons = new[] { "TablesPanelButton", "SqlPanelButton", "SaveButton", "AnalyzeButton", "LayoutButton", "FieldsButton", "TypesButton", "FavoritesButton", "PerspectiveFavoritesButton" }
            .Select(name => Assert.IsAssignableFrom<ButtonBase>(page.FindName(name))).ToList();
        Assert.All(buttons, button => Assert.NotEmpty(Assert.IsType<string>(button.ToolTip)));
        Assert.All(buttons, button => Assert.NotEmpty(AutomationProperties.GetName(button)));
        Assert.All(buttons.Select(button => button.Content).Concat(otherIcons), icon => Assert.NotNull(icons.FindIcon((string)icon)));

        // The number of tables never stops the mouse.
        Assert.False(Find<TextBlock>(page, "TableCount").IsHitTestVisible);
    }

    private static async Task CheckViewsProceduresAndFunctionsAsync(WorkspacePage page, WorkspaceViewModel workspace, DiagramServiceTests.ExplorationStub exploration)
    {
        var tabs = Find<TabControl>(page, "PanelTabs");
        var tab = Find<TabItem>(page, "ViewsTab");
        var procedures = Find<TabItem>(page, "ProceduresTab");
        var functions = Find<TabItem>(page, "FunctionsTab");
        Assert.All([tab, procedures, functions], item => Assert.Equal(Visibility.Collapsed, item.Visibility));
        workspace.Show(null);
        exploration.Structure = WorkspaceViewModelTests.CreateChainWithViewsProceduresAndFunctions();
        await workspace.AnalyzeAsync();
        await Dispatcher.Yield(DispatcherPriority.Background);
        Assert.All([tab, procedures, functions], item => Assert.Equal(Visibility.Visible, item.Visibility));

        // The icons stay on one line, even with the number of tables of the edited perspective.
        workspace.Perspectives.Start();
        page.UpdateLayout();
        var items = tabs.Items.Cast<TabItem>().ToList();
        Assert.Single(items.Select(item => item.TranslatePoint(new Point(), tabs).Y).Distinct());
        Assert.Equal(5, items.Select(PanelTab.GetIconName).Distinct().Count());
        Assert.All(items, item => Assert.NotNull(new IconService().FindIcon(PanelTab.GetIconName(item))));
        Assert.Equal((null, "0"), (PanelTab.GetBadge(tab), PanelTab.GetBadge(items[^1])));
        workspace.Perspectives.Cancel();
        Assert.Null(PanelTab.GetBadge(items[^1]));

        // The name of a tab is its tooltip, its accessible name and the title of its content.
        foreach (var item in items)
        {
            item.IsSelected = true;
            page.UpdateLayout();
            Assert.Equal(item.Header, item.ToolTip);
            Assert.Equal(item.Header, new TabItemAutomationPeer(item, new TabControlAutomationPeer(tabs)).GetName());
            Assert.Equal(item.Header, ((TextBlock)tabs.Template.FindName("SelectedHeader", tabs)).Text);
        }

        tab.IsSelected = true;
        page.UpdateLayout();
        var panel = Find<DependentPanel>(page, "ViewsContent");
        Assert.Equal(Visibility.Visible, Find<TextBlock>(panel, "Notice").Visibility);
        var list = Find<ItemsControl>(panel, "List");
        var constant = (Button)GetFirstRow(list).Children[1];
        Assert.Equal(("Constant", true, "This view uses no table of this database."), (constant.Content, constant.Opacity < 1, constant.ToolTip));
        Find<SearchField>(panel, "SearchBox").Text = "totals";
        page.UpdateLayout();
        var row = GetFirstRow(list);
        row.Children[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("Table1 Table4", exploration.Explored[^1]);
        Assert.Equal(Visibility.Collapsed, row.Children[0].Visibility);
        workspace.Perspectives.Start();
        Assert.Equal("Add Totals to the perspective", AutomationProperties.GetName(row.Children[0]));
        row.Children[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("Remove Totals from the perspective", AutomationProperties.GetName(row.Children[0]));
        Assert.Equal(2, workspace.Perspectives.Tables.Count);
        workspace.Perspectives.Cancel();
        Find<SearchField>(panel, "SearchBox").Text = "nothing";
        Assert.Equal((0, Visibility.Visible), (list.Items.Count, Find<TextBlock>(panel, "NoMatch").Visibility));

        CheckTableUsers(page, workspace, exploration);
        CheckPanels(page, workspace);
        procedures.IsSelected = true;
        page.UpdateLayout();
        panel = Find<DependentPanel>(page, "ProceduresContent");
        Assert.Equal(("Search procedures", Visibility.Collapsed), (Find<SearchField>(panel, "SearchBox").Label, Find<TextBlock>(panel, "Notice").Visibility));
        GetFirstRow(Find<ItemsControl>(panel, "List")).Children[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("Table1 Table2 Table4 Table5", string.Join(' ', exploration.Explored[^1].Split(' ').Order()));

        functions.IsSelected = true;
        page.UpdateLayout();
        panel = Find<DependentPanel>(page, "FunctionsContent");
        Assert.Equal("Search functions", Find<SearchField>(panel, "SearchBox").Label);
        GetFirstRow(Find<ItemsControl>(panel, "List")).Children[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("Table3", exploration.Explored[^1]);

        // The tabs leave with the last object of their kind.
        exploration.Structure = WorkspaceViewModelTests.CreateStructure("Orders");
        workspace.Show(null);
        await workspace.AnalyzeAsync();
        await Dispatcher.Yield(DispatcherPriority.Background);
        Assert.All([tab, procedures, functions], item => Assert.Equal(Visibility.Collapsed, item.Visibility));
        Assert.Equal(0, tabs.SelectedIndex);
    }

    private static void CheckPanels(WorkspacePage page, WorkspaceViewModel workspace)
    {
        var item = workspace.Views.Items.First(view => view.Name == "Totals");
        item.Source.Definition = "CREATE VIEW Totals AS\r\n\tSELECT 1";
        workspace.Show(null);
        page.UpdateLayout();
        var button = Find<Button>(page, "SqlPanelButton");
        var panel = Find<Border>(page, "SqlPanel");
        Assert.Equal((false, Visibility.Collapsed), (button.IsEnabled, panel.Visibility));
        workspace.ShowTables(item);
        page.UpdateLayout();
        Assert.Equal((true, Visibility.Visible, "Hide the SQL panel"), (button.IsEnabled, panel.Visibility, AutomationProperties.GetName(button)));
        Assert.Equal((260, 300), (Find<Border>(page, "TablePanel").ActualWidth, panel.ActualWidth));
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
        Assert.Equal((Visibility.Collapsed, "Show the SQL panel"), (panel.Visibility, AutomationProperties.GetName(button)));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        page.UpdateLayout();
        Assert.Equal((Visibility.Visible, 250), (panel.Visibility, panel.ActualWidth));
        Find<Button>(page, "TablesPanelButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        page.UpdateLayout();
        Assert.Equal(Visibility.Collapsed, Find<Border>(page, "TablePanel").Visibility);
        Find<Button>(page, "TablesPanelButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        page.UpdateLayout();

        // A narrow window shows one panel, and the diagram keeps its place.
        page.Measure(new Size(480, 400));
        page.Arrange(new Rect(0, 0, 480, 400));
        page.UpdateLayout();
        Assert.Equal((Visibility.Visible, Visibility.Collapsed), (Find<Border>(page, "TablePanel").Visibility, panel.Visibility));
        Assert.InRange(Find<ContentPresenter>(page, "Viewer").ActualWidth, 200, 220);
        page.Measure(new Size(800, 600));
        page.Arrange(new Rect(0, 0, 800, 600));
        page.UpdateLayout();
        Assert.Equal((Visibility.Visible, Visibility.Visible), (Find<Border>(page, "TablePanel").Visibility, panel.Visibility));

        // Without SQL text, only the reason is shown.
        workspace.ShowTables(workspace.Views.Items.First(view => view.Name == "Names"));
        page.UpdateLayout();
        Assert.Equal(("The SQL text of this view cannot be read.", Visibility.Collapsed), (Find<TextBlock>(content, "Notice").Text, viewer.Visibility));
    }

    private static void CheckTableUsers(WorkspacePage page, WorkspaceViewModel workspace, DiagramServiceTests.ExplorationStub exploration)
    {
        Find<TabControl>(page, "PanelTabs").SelectedIndex = 0;
        Find<SearchField>(page, "SearchBox").Text = "Table4";
        page.UpdateLayout();
        var tables = Find<ItemsControl>(page, "TableList");
        var button = (Button)GetFirstRow(tables).Children[1];
        Assert.Equal((Visibility.Visible, 3, "Used by 3 objects"), (button.Visibility, button.Content, AutomationProperties.GetName(button)));

        // The button that adds the table takes this place during the edition of a perspective.
        workspace.Perspectives.Start();
        Assert.Equal((Visibility.Collapsed, Visibility.Visible), (button.Visibility, GetFirstRow(tables).Children[0].Visibility));
        workspace.Perspectives.Cancel();

        var panel = Find<TableUsersPanel>(page, "UsersContent");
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
        Assert.Equal("Table1 Table4", exploration.Explored[^1]);
        Assert.Equal(Visibility.Visible, panel.Visibility);

        Find<Button>(panel, "BackButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal((Visibility.Collapsed, "Table4", 1), (panel.Visibility, Find<SearchField>(page, "SearchBox").Text, tables.Items.Count));
    }

    // The application adds the choice below the page of the module.
    private static async Task CheckDisplaySettingsAsync()
    {
        var repository = new DisplaySettingsViewModelTests.RepositoryStub();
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

    private static async Task CheckPerspectivesAsync(WorkspacePage page, WorkspaceViewModel workspace)
    {
        var tabs = Find<TabControl>(page, "PanelTabs");
        var panel = Find<PerspectivePanel>(page, "PerspectiveContent");
        Assert.Equal("Perspectives", ((TabItem)tabs.Items[^1]).Header);
        tabs.SelectedIndex = tabs.Items.Count - 1;
        page.UpdateLayout();
        Assert.Equal("No perspectives yet.", ((TextBlock)panel.FindName("ListMessage")).Text);
        ((Button)panel.FindName("NewButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(workspace.Perspectives.IsEditing);
        page.UpdateLayout();
        var save = (Button)panel.FindName("SavePerspectiveButton");
        var message = (TextBlock)panel.FindName("Message");
        Assert.Equal((false, "Enter a name."), (save.IsEnabled, message.Text));
        ((TextBox)panel.FindName("NameBox")).Text = "Billing";
        Assert.Equal((false, "Add at least one table."), (save.IsEnabled, message.Text));

        // The first row of the other tab adds its table.
        tabs.SelectedIndex = 0;
        Find<SearchField>(page, "SearchBox").Text = "";
        page.UpdateLayout();
        var add = (Button)GetFirstRow(Find<ItemsControl>(page, "TableList")).Children[0];
        Assert.Equal(Visibility.Visible, add.Visibility);
        add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(("ic_fluent_checkmark_20_regular", "Perspectives (1)"), (add.Content, ((TabItem)tabs.Items[^1]).Header));

        // The check mark removes the table, then the button adds it again.
        Assert.StartsWith("Remove ", AutomationProperties.GetName(add));
        add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("ic_fluent_add_20_regular", add.Content);
        Assert.StartsWith("Add ", AutomationProperties.GetName(add));
        add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal((true, ""), (save.IsEnabled, message.Text));
        Assert.Single(((ItemsControl)panel.FindName("ChosenTables")).Items);
        save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        while (workspace.Perspectives.IsEditing)
            await Dispatcher.Yield(DispatcherPriority.Background);
        Assert.Single(((ItemsControl)panel.FindName("PerspectiveList")).Items);
        Assert.True(page.ConfirmClose());

        // The pen opens the same editor, already filled.
        tabs.SelectedIndex = tabs.Items.Count - 1;
        page.UpdateLayout();
        var row = GetFirstRow((ItemsControl)panel.FindName("PerspectiveList"));
        Assert.Equal(["Delete the perspective Billing", "Edit the perspective Billing", "Billing"],
            row.Children.OfType<Button>().Select(button => AutomationProperties.GetName(button) is { Length: > 0 } name ? name : button.Content));
        row.Children[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(("Billing", 1), (((TextBox)panel.FindName("NameBox")).Text, ((ItemsControl)panel.FindName("ChosenTables")).Items.Count));
        Assert.True(page.ConfirmClose());
        workspace.Perspectives.Cancel();
    }

    // A button to add the table to a perspective, then the table.
    private static DockPanel GetFirstRow(ItemsControl list) =>
        (DockPanel)VisualTreeHelper.GetChild(list.ItemContainerGenerator.ContainerFromIndex(0), 0);

    internal static void Run(Func<Task> check)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var frame = new DispatcherFrame();
        var task = check();
        task.ContinueWith(_ => frame.Continue = false, TaskScheduler.FromCurrentSynchronizationContext());
        Dispatcher.PushFrame(frame);
        task.GetAwaiter().GetResult();
    }

    private static void CheckPanels(WelcomePage page, string? visiblePanel)
    {
        foreach (var name in new[] { "ListPanel", "EmptyPanel", "ErrorPanel" })
            Assert.Equal(name == visiblePanel ? Visibility.Visible : Visibility.Collapsed, Find<StackPanel>(page, name).Visibility);
        Assert.Equal(visiblePanel is null ? Visibility.Visible : Visibility.Collapsed, Find<TextBlock>(page, "LoadingText").Visibility);
    }

    private static void CheckList(WelcomePage page, params string[] names)
    {
        Assert.Equal(names, Find<DatabaseList>(page, "RecentList").Items.Select(item => item.Name));
    }

    private static void CheckDatabasesPanel(IList<DatabaseItemViewModel> items)
    {
        var panel = new DatabasesPanel();
        var list = Find<DatabaseList>(panel, "List");
        var search = Find<SearchField>(panel, "SearchBox");
        var message = Find<TextBlock>(panel, "Message");
        IEnumerable<string> GetNames() => list.Items.Select(item => item.Name);

        panel.Clear(500);
        Assert.Equal("Loading databases...", message.Text);
        panel.Show(items, 1, null);
        Assert.Equal(["A", "Archives", "B", "C", "D", "Sales"], GetNames());
        Assert.Equal("Sales", Assert.Single(list.Items, item => item.IsOpen).Name);
        Assert.Equal("", message.Text);

        search.Text = " ar ";
        Assert.Equal(["Archives"], GetNames());
        search.Text = "unknown";
        Assert.Equal((0, "No databases match your search."), (list.Items.Count, message.Text));
        panel.Clear(500);
        Assert.Equal("", search.Text);
        panel.Show([], null, null);
        Assert.Equal("No databases yet.", message.Text);
        panel.Show([], null, "Locked.");
        Assert.Equal("Locked.", message.Text);

        panel.Types = [];
        Assert.Equal(Visibility.Visible, Find<TextBlock>(panel, "NoTypeText").Visibility);
        panel.Types = [new() { ContributionId = "one", Label = "One", ModuleName = "First module" }];
        Assert.Equal(Visibility.Collapsed, Find<TextBlock>(panel, "NoTypeText").Visibility);
    }

    // The lines stay the same, because a new line would lose the keyboard and close the panel.
    private static async Task CheckAnalysisInPanelAsync(DatabaseListViewModelTests.DatabasesStub databases)
    {
        var structure = new TaskCompletionSource<IDatabaseStructure>();
        using var analysis = new AnalysisService(new AnalysisServiceTests.StructuresStub { Analysis = () => structure.Task }, new StatusService());
        var savedDatabases = CreateSavedDatabases(databases, analysis, new DiagramServiceTests.DiagramsStub());
        var panel = new DatabasesPanel();
        var list = Find<DatabaseList>(panel, "List");
        panel.AnalyzeRequested += async item => await savedDatabases.Analysis.AnalyzeAsync(item.Database);
        savedDatabases.Analysis.Started += _ => panel.ShowAnalyses(savedDatabases.Analysis);
        panel.Clear(500);
        panel.Show((await savedDatabases.GetDatabasesAsync()).Databases, null, null);
        panel.Measure(new Size(double.PositiveInfinity, 400));
        panel.Arrange(new Rect(panel.DesiredSize));
        panel.UpdateLayout();
        Assert.InRange(panel.ActualWidth, 320, 500);

        var rows = Find<ItemsControl>(list, "Rows").ItemContainerGenerator;
        var container = (ContentPresenter)rows.ContainerFromIndex(0);
        var row = (Grid)((Border)VisualTreeHelper.GetChild(container, 0)).Child;
        var item = list.Items[0];
        var button = row.Children.OfType<Button>().Single(child => AutomationProperties.GetName(child) == $"Analyze {item.Name}");
        var details = item.Details;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal((true, "Analyzing...", ""), (item.IsAnalyzing, item.DetailsText, item.ErrorText));
        Assert.Equal((true, "The analysis is running"), (button.IsEnabled, button.ToolTip));
        Assert.Single(list.Items, other => other.IsAnalyzing);

        // A panel opened again also shows it.
        Assert.Single((await savedDatabases.GetDatabasesAsync()).Databases, other => other.IsAnalyzing);

        structure.SetException(new InvalidOperationException("No password."));
        while (savedDatabases.Analysis.IsRunning(item.Database))
            await Dispatcher.Yield(DispatcherPriority.Background);
        panel.Show((await savedDatabases.GetDatabasesAsync()).Databases, null, null);
        Assert.Same(item, list.Items[0]);
        Assert.Same(container, rows.ContainerFromIndex(0));
        Assert.Equal((false, details, "The last analysis failed: No password."), (item.IsAnalyzing, item.DetailsText, item.ErrorText));
    }

    private static T Find<T>(FrameworkElement page, string name) => Assert.IsType<T>(page.FindName(name));

    private class SyntaxServiceStub : ISqlSyntaxService
    {
        public ISqlSyntax? GetSyntax(IDatabase database) => new SqlHighlightingTests.SyntaxStub();
    }
}
