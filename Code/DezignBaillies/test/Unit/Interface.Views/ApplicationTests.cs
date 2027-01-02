using System.Windows.Media;
using Bootstrap;
using DezignBaillies.Adapters;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Modules;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Dtos;
using DezignBaillies.Services;
using DezignBaillies.Theming.Services;
using DezignBaillies.ViewModels.Databases;
using DezignBaillies.Views;
using DezignBaillies.Views.DialogHost;
using DezignBaillies.Views.DialogHost.Pages.Modules;
using DezignBaillies.Views.DialogHost.Pages.Settings;
using DezignBaillies.Views.PageHost;
using Microsoft.Extensions.DependencyInjection;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ApplicationTests
{
    // WPF allows one application per process, so one test checks all the pages.
    [Fact]
    public void MainWindowPagesAndDialogsShowTheirContent() => WpfApplication.Run(app =>
    {
        using var bindingErrors = new BindingErrorListener();
        var services = new ServiceCollection().Initialize(InterfaceTypeEnum.Wpf);
        DezignBaillies.App.AddInterface(services);
        services.AddSingleton<ISettingsRepository>(new SettingsRepositoryStub());
        services.AddSingleton<IDatabaseStructureService>(new DatabaseStructureServiceStub());
        services.AddSingleton<IDatabaseComparisonService>(new DatabaseComparisonServiceStub());
        using var provider = services.BuildServiceProvider();
        var settings = provider.GetRequiredService<UserPreferencesService>();
        var modules = provider.GetRequiredService<ModulesAdapter>();
        var analysis = provider.GetRequiredService<AnalysisService>();
        var main = provider.GetRequiredService<MainWindow>();
        CheckEmptyConnectionMenu(provider.GetRequiredService<SavedDatabasesViewModel>());
        WpfApplication.Wait(() => CheckTitleAsync(main, analysis));
        WpfApplication.Wait(ComparisonPageChecks.CheckAsync);
        WpfApplication.Wait(TextComparisonChecks.CheckAsync);
        WpfApplication.Wait(WelcomePageChecks.CheckAsync);
        WpfApplication.Wait(DatabasePageChecks.CheckAsync);
        var modulesPage = new ModulesPage(modules);
        var modulesDialog = new ModalDialog("Modules", modulesPage, "ic_fluent_puzzle_piece_24_regular");
        var grid = Assert.IsType<System.Windows.Controls.DataGrid>(modulesPage.FindName("ModuleList"));
        var status = Assert.IsType<System.Windows.Controls.DataGridTemplateColumn>(grid.Columns[0]);
        Assert.Equal("Modules", modulesDialog.Title);
        modulesDialog.Close();
        Assert.NotNull(main.Icon);
        var dialog = new ModalDialog("Settings", new SettingsPage(settings, new MessageDialog(), new FileDialog()));
        Assert.Equal("Settings", dialog.Title);
        foreach (var theme in new[] { "Light", "HighContrast", "Dark" })
        {
            ThemeService.ApplyTheme(theme);
            CheckStatus(status, ModuleLoadStatusEnum.Loaded, "Loaded", "App.StatusSuccess");
            CheckStatus(status, ModuleLoadStatusEnum.NotLoaded, "Not loaded", "App.StatusError");
            CheckStatus(status, ModuleLoadStatusEnum.NotCompatible, "Not compatible", "App.TextMuted");
        }

        // WPF only writes a wrong binding in its trace. The theme looks for an IsPreferred property that no object of the application has.
        Assert.DoesNotContain(bindingErrors.Messages, message => message.Contains("path error") && !message.Contains("'IsPreferred'"));
    });

    // The title names the opened database, then becomes the one of the application again.
    private static async Task CheckTitleAsync(MainWindow main, AnalysisService analysis)
    {
        var name = main.Title;
        var factory = new EntityFactory();
        var text = (System.Windows.Controls.TextBlock)main.FindName("DatabaseText");
        Assert.Equal("Open a database", text.Text);
        var workspace = new WorkspaceSetup().Create(factory.CreateDatabase(1, "Sales", null, null, null), false, analysis);
        main.ShowWorkspace(workspace);
        Assert.Equal(($"Sales - {name}", "Sales"), (main.Title, text.Text));
        workspace.TakeConnection(factory.CreateDatabase(1, "Sales 2", null, null, null));
        Assert.Equal(($"Sales 2 - {name}", "Sales 2"), (main.Title, text.Text));
        var page = (DatabasePage)((System.Windows.Controls.ContentControl)main.FindName("PageHost")).Content;
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);

        // A tool covers the page, which is the same one after it.
        var pageHost = (System.Windows.Controls.ContentControl)main.FindName("PageHost");
        var toolHost = (System.Windows.Controls.ContentControl)main.FindName("ToolHost");
        ((System.Windows.Controls.MenuItem)main.FindName("CompareMenuItem")).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        var tool = Assert.IsType<ComparisonPage>(toolHost.Content);
        Assert.Equal((System.Windows.Visibility.Collapsed, System.Windows.Visibility.Visible), (pageHost.Visibility, toolHost.Visibility));
        ((System.Windows.Controls.Button)tool.FindName("BackButton")).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert.Null(toolHost.Content);
        Assert.Same(page, pageHost.Content);
        Assert.Equal((System.Windows.Visibility.Visible, $"Sales 2 - {name}"), (pageHost.Visibility, main.Title));

        ((System.Windows.Controls.Button)page.FindName("BackButton")).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert.Equal((name, "Open a database"), (main.Title, text.Text));

        // The home page opens the same tool as the menu.
        var welcome = Assert.IsType<WelcomePage>(pageHost.Content);
        ((System.Windows.Controls.Button)welcome.FindName("CompareButton")).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        ((System.Windows.Controls.Button)Assert.IsType<ComparisonPage>(toolHost.Content).FindName("BackButton")).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert.Equal(System.Windows.Visibility.Visible, pageHost.Visibility);
    }

    private static void CheckEmptyConnectionMenu(SavedDatabasesViewModel savedDatabases)
    {
        var menu = new WelcomePage { SavedDatabases = savedDatabases }.CreateConnectionMenu();
        var item = Assert.IsType<System.Windows.Controls.MenuItem>(Assert.Single(menu.Items));
        Assert.Equal("No database modules available", item.Header);
        Assert.False(item.IsEnabled);
    }

    private static void CheckStatus(System.Windows.Controls.DataGridTemplateColumn column,
        ModuleLoadStatusEnum loadStatus, string text, string resource)
    {
        var presenter = new System.Windows.Controls.ContentPresenter
        {
            ContentTemplate = column.CellTemplate,
            Content = new ModuleDto { Name = "Example", FilePath = "module.json", Status = loadStatus }
        };
        presenter.Measure(new System.Windows.Size(128, 36));
        presenter.Arrange(new System.Windows.Rect(0, 0, 128, 36));
        var cell = Assert.IsType<System.Windows.Controls.StackPanel>(VisualTreeHelper.GetChild(presenter, 0));
        var dot = Assert.IsType<System.Windows.Shapes.Ellipse>(cell.Children[0]);
        Assert.Same(cell.FindResource(resource), dot.Fill);
        Assert.Equal(text, Assert.IsType<System.Windows.Controls.TextBlock>(cell.Children[1]).Text);
    }
}
