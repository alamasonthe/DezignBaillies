using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Windows.Media;
using DesignSystem.Icons;
using DesignSystem.Themes;
using DezignBaillies.Theming.Services;
using DezignBaillies.Adapters;
using DezignBaillies.Dtos;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Workspace;
using DezignBaillies.Application;
using Bootstrap;
using Microsoft.Extensions.DependencyInjection;
using DezignBaillies.Views.DialogHost.Pages.Modules;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Contracts.ModuleFeatures.SqlSyntax;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Views.PageHost;
using DezignBaillies.Views;
using DezignBaillies.Views.DialogHost;
using DezignBaillies.Views.DialogHost.Pages.Settings;
using Xunit;
using DezignBaillies.Contracts.Modules;

namespace Unit;

[Trait("Nature", "Unit")]
public class ThemingTests
{
    [Theory]
    [InlineData("Regular")]
    [InlineData("Filled")]
    public void EmbeddedIconsProduceVectorPaths(string variant)
    {
        using var stream = typeof(IconService).Assembly.GetManifestResourceStream(
            $"DesignSystem.Icons.FluentSystemIcons-{variant}.json");
        Assert.NotNull(stream);
        var names = JsonSerializer.Deserialize<Dictionary<string, int>>(stream);
        Assert.NotNull(names);
        Assert.NotEmpty(names);
        IIconService icons = new IconService();
        foreach (var name in names.Keys)
        {
            var icon = icons.GetIcon(name);
            Assert.True(icon.Width > 0 && icon.Height > 0);
            Assert.False(Geometry.Parse(icon.PathData).IsEmpty(), name);
        }
    }

    [Fact]
    public void AppLoadsThemesAndFluentIcons()
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = new DezignBaillies.App();
                try
                {
                    app.InitializeComponent();
                    var settings = new ApplicationSettingsService(new ApplicationSettingsServiceTests.SettingsStub());
                    using var provider = new ServiceCollection().Initialize(InterfaceTypeEnum.Wpf).BuildServiceProvider();
                    var modules = new ModulesAdapter(provider.GetRequiredService<IModuleLoadReport>());
                    var connections = new ConnectionsService(provider.GetRequiredService<IFeatureCatalog>(),
                        provider.GetRequiredService<IDatabaseAnalysisService>());
                    var databases = new DatabasesService(provider.GetRequiredService<IApplicationStorage>(),
                        provider.GetRequiredService<IDatabaseService>(), provider.GetRequiredService<IDisplayModelService>(), provider.GetRequiredService<IFeatureCatalog>(), TimeProvider.System);
                    using var analysis = new AnalysisService(new AnalysisServiceTests.StructuresStub { Analysis = () => throw new NotSupportedException() });
                    var main = new MainWindow(settings, connections, databases, analysis,
                        new DiagramService(provider.GetRequiredService<IDatabaseExplorationService>(),
                            provider.GetRequiredService<IDatabaseDiagramService>(), provider.GetRequiredService<IDiagramStorage>(), provider.GetRequiredService<IFavoriteService>()),
                        provider.GetRequiredService<IPerspectiveService>(), provider.GetRequiredService<IDisplayModelService>(), provider.GetRequiredService<ISqlSyntaxService>(), modules,
                        new ComparisonViewModelTests.ServiceStub(), provider.GetRequiredService<IMigrationService>(), provider.GetRequiredService<IScriptStorage>());
                    CheckEmptyConnectionMenu(connections);
                    WelcomePageChecks.Run(() => CheckTitleAsync(main, analysis));
                    WelcomePageChecks.Run(ComparisonViewModelTests.CheckPageAsync);
                    WelcomePageChecks.Run(WelcomePageChecks.CheckAsync);
                    WelcomePageChecks.Run(WelcomePageChecks.CheckWorkspaceAsync);
                    var modulesPage = new ModulesPage(modules);
                    var modulesDialog = new ModalDialog("Modules", modulesPage, "ic_fluent_puzzle_piece_24_regular");
                    var grid = Assert.IsType<System.Windows.Controls.DataGrid>(modulesPage.FindName("ModuleList"));
                    var status = Assert.IsType<System.Windows.Controls.DataGridTemplateColumn>(grid.Columns[0]);
                    Assert.Equal("Modules", modulesDialog.Title);
                    modulesDialog.Close();
                    Assert.NotNull(main.Icon);
                    var dialog = new ModalDialog("Settings", new SettingsPage(settings));
                    Assert.Equal("Settings", dialog.Title);
                    Assert.Equal(2, app.Resources.MergedDictionaries.Count);
                    var icons = new IconService();
                    var colors = new HashSet<Color>();
                    foreach (string theme in new[] { "Light", "HighContrast", "Dark" })
                    {
                        ThemeService.ApplyTheme(theme);
                        CheckStatus(status, LoadStatusEnum.Loaded, "Loaded", "App.StatusSuccess");
                        CheckStatus(status, LoadStatusEnum.NotLoaded, "Not loaded", "App.StatusError");
                        CheckStatus(status, LoadStatusEnum.NotCompatible, "Not compatible", "App.TextMuted");
                        Assert.Equal(theme, ThemeService.CurrentTheme);
                        var definition = ThemeCatalog.Resolve(theme);
                        var icon = icons.GetIcon(definition.IconName);
                        Assert.False(Geometry.Parse(icon.PathData).IsEmpty());
                        foreach (var (role, hex) in definition.Colors)
                        {
                            var expected = (Color)ColorConverter.ConvertFromString(hex);
                            Assert.Equal(expected, app.FindResource($"App.Color.{role}"));
                            Assert.Equal(expected, Assert.IsType<SolidColorBrush>(app.FindResource($"App.{role}")).Color);
                        }
                        var brush = Assert.IsType<SolidColorBrush>(app.FindResource("App.Background"));
                        Assert.True(colors.Add(brush.Color));
                    }
                    var button = new System.Windows.Controls.Button
                    {
                        Style = (System.Windows.Style)app.FindResource("App.IconButton"),
                        Content = "ic_fluent_star_20_filled"
                    };
                    button.Measure(new System.Windows.Size(30, 30));
                    button.Arrange(new System.Windows.Rect(0, 0, 30, 30));
                    var image = new System.Windows.Media.Imaging.RenderTargetBitmap(30, 30, 96, 96, PixelFormats.Pbgra32);
                    image.Render(button);
                    var pixels = new byte[30 * 30 * 4];
                    image.CopyPixels(pixels, 120, 0);
                    Assert.Contains(pixels, value => value != 0);

                    foreach (var style in new[] { "App.IconButton", "App.FluentButtonClose" })
                    {
                        button.Style = (System.Windows.Style)app.FindResource(style);
                        button.Measure(new System.Windows.Size(30, 30));
                        button.Arrange(new System.Windows.Rect(0, 0, 30, 30));
                        image.Render(button);
                        foreach (var point in new[] { new System.Windows.Point(15, 15), new System.Windows.Point(2, 2) })
                        {
                            // The off-screen button has no input source. Skip non-interactive icon visuals.
                            System.Windows.DependencyObject? target = null;
                            VisualTreeHelper.HitTest(button,
                                visual => visual is System.Windows.UIElement { IsHitTestVisible: false }
                                    ? HitTestFilterBehavior.ContinueSkipSelfAndChildren
                                    : HitTestFilterBehavior.Continue,
                                hit =>
                                {
                                    target = hit.VisualHit;
                                    return HitTestResultBehavior.Stop;
                                },
                                new PointHitTestParameters(point));
                            Assert.IsType<System.Windows.Controls.Border>(target);
                        }
                    }
                }
                finally
                {
                    app.Shutdown();
                }
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    // The title names the opened database, then becomes the one of the application again.
    private static async Task CheckTitleAsync(MainWindow main, AnalysisService analysis)
    {
        var name = main.Title;
        var factory = new EntityFactory();
        var text = (System.Windows.Controls.TextBlock)main.FindName("DatabaseText");
        Assert.Equal("Open a database", text.Text);
        var workspace = new WorkspaceViewModel(factory.CreateDatabase(1, "Sales", null, null, null, factory.CreateDatabaseStructure([])), false, analysis,
            new DiagramService(new DiagramServiceTests.ExplorationStub(), new DiagramServiceTests.DiagramsStub(), new DiagramServiceTests.StorageStub(), new DiagramServiceTests.FavoritesStub()),
            new PerspectivesViewModelTests.ServiceStub(new PerspectivesViewModelTests.RepositoryStub()), new DisplaySettingsViewModelTests.RepositoryStub().CreateService());
        main.ShowWorkspace(workspace);
        Assert.Equal(($"Sales - {name}", "Sales"), (main.Title, text.Text));
        workspace.TakeConnection(factory.CreateDatabase(1, "Sales 2", null, null, null, factory.CreateDatabaseStructure([])));
        Assert.Equal(($"Sales 2 - {name}", "Sales 2"), (main.Title, text.Text));
        var page = (WorkspacePage)((System.Windows.Controls.ContentControl)main.FindName("PageHost")).Content;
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
    }

    private static void CheckEmptyConnectionMenu(ConnectionsService connections)
    {
        var menu = new DatabaseActions { Connections = connections }.CreateConnectionMenu(() => throw new NotSupportedException());
        var item = Assert.IsType<System.Windows.Controls.MenuItem>(Assert.Single(menu.Items));
        Assert.Equal("No database modules available", item.Header);
        Assert.False(item.IsEnabled);
    }

    private static void CheckStatus(System.Windows.Controls.DataGridTemplateColumn column,
        LoadStatusEnum loadStatus, string text, string resource)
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
