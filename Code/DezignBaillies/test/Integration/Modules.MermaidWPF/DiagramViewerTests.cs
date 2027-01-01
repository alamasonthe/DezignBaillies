using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DezignBaillies.Application;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Modules;
using Mermaid;
using MermaidWPF;
using Microsoft.Web.WebView2.Wpf;
using ModuleProvider;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public class DiagramViewerTests
{
    [Fact]
    public Task SwitchingIsolatedViewersKeepsOneWinRtRuntimeAsync() => InWindowAsync(async (window, token) =>
    {
        var provider = new FileModuleProvider(Path.Combine(AppContext.BaseDirectory, "Modules"),
            new InterfaceContext { InterfaceType = InterfaceTypeEnum.Wpf }, type => Activator.CreateInstance(type)!);
        var modules = await provider.LoadModulesAsync();
        var viewers = modules.SelectMany(module => module.Contributions)
            .ToDictionary(item => item.ContributionInfo.Format!, item => Assert.IsAssignableFrom<IDiagramVisualization>(item.Instance));
        var contexts = viewers.Values.Select(viewer => AssemblyLoadContext.GetLoadContext(viewer.GetType().Assembly)!).ToList();
        Assert.Equal(2, contexts.Distinct().Count());
        var drawio = """<mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/><mxCell id="table1" value="Orders" vertex="1" parent="1"><mxGeometry width="120" height="40" as="geometry"/></mxCell></root></mxGraphModel>""";
        var mermaid = "erDiagram\n    table1[\"Orders\"] {\n        int Id PK\n    }";
        foreach (var format in new[] { "drawio", "mermaid", "drawio" })
        {
            var previous = window.Content as IDisposable;
            var viewer = Assert.IsAssignableFrom<ContentControl>(
                await viewers[format].GetViewerAsync(format == "drawio" ? drawio : mermaid));
            window.Content = viewer;
            previous?.Dispose();
            await WaitForIsolatedDiagramAsync(viewer, token);
        }

        var runtimes = contexts.Select(context => context.LoadFromAssemblyName(new AssemblyName("WinRT.Runtime")));
        Assert.Same(AssemblyLoadContext.Default, AssemblyLoadContext.GetLoadContext(Assert.Single(runtimes.Distinct())));
    });

    // The WebView2 control type is private to each module's load context.
    private static async Task WaitForIsolatedDiagramAsync(ContentControl viewer, CancellationToken token)
    {
        while (true)
        {
            if (viewer.Content is TextBlock error)
                Assert.Fail(error.Text);
            var browser = viewer.Content;
            var core = browser.GetType().GetProperty("CoreWebView2")!.GetValue(browser);
            if (core is not null)
            {
                var execute = core.GetType().GetMethod("ExecuteScriptAsync", [typeof(string)])!;
                var result = (Task<string>)execute.Invoke(core, ["!!document.querySelector('#diagram svg')"])!;
                if (await result == "true")
                    return;
            }
            await Task.Delay(50, token);
        }
    }

    [Fact]
    public Task DeclaredViewerDrawsTheGeneratedDiagramAndUpdatesItAsync() => InWindowAsync(async (window, token) =>
    {
        var content = CreateContent(ColumnDisplayEnum.All);
        var viewer = await OpenAsync(window, await GenerateAsync(content), token);
        viewer.ColumnMarks = new Dictionary<ColumnMarkEnum, IDictionary<string, bool>>
        {
            [ColumnMarkEnum.Favorite] = new Dictionary<string, bool> { ["table1.2"] = true },
            [ColumnMarkEnum.PerspectiveFavorite] = new Dictionary<string, bool> { ["table1.2"] = false }
        };
        viewer.ClickableTables = ["table1"];
        var browser = Assert.IsType<WebView2CompositionControl>(viewer.Content);
        await WaitForPageAsync(viewer, browser,
            "document.querySelector('[data-column-id=\"table1.2\"][data-kind=\"Favorite\"]') !== null", token);

        var inside = await browser.ExecuteScriptAsync("""
            (() => {
                const row = document.querySelector('[data-table-id="table1"] [data-id="Name"]');
                const bounds = row.querySelector('rect').getBoundingClientRect();
                const textEnd = Math.max(...[...row.querySelectorAll('text')].map(t => t.getBoundingClientRect().right));
                const perspective = document.querySelector('[data-kind="PerspectiveFavorite"]').getBoundingClientRect();
                const favorite = document.querySelector('[data-kind="Favorite"]').getBoundingClientRect();
                return textEnd < perspective.left && perspective.right < favorite.left && favorite.right < bounds.right &&
                    [perspective, favorite].every(mark => mark.top > bounds.top && mark.bottom < bounds.bottom);
            })()
            """);
        Assert.Equal("true", inside);

        var text = await ReadAsync(browser, "document.querySelector('#diagram svg').textContent");
        Assert.Contains("Customers", text);
        Assert.Contains("Orders", text);
        Assert.Contains("CustomerId", text);
        Assert.Contains("Buyer", text);
        Assert.Equal("2", await ReadAsync(browser, "String(document.querySelectorAll('[data-table-id]').length)"));

        var marked = new TaskCompletionSource<(ColumnMarkEnum Kind, string Id)>(TaskCreationOptions.RunContinuationsAsynchronously);
        viewer.MarkClicked += (kind, id) => marked.TrySetResult((kind, id));
        await browser.ExecuteScriptAsync("""
            document.querySelector('[data-column-id="table1.2"][data-kind="Favorite"]')
                .dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
            """);
        Assert.Equal((ColumnMarkEnum.Favorite, "table1.2"), await marked.Task.WaitAsync(TimeSpan.FromSeconds(5), token));

        var scale = await ReadAsync(browser, "document.querySelector('#percentage').textContent");
        await browser.ExecuteScriptAsync("document.querySelector('#zoomIn').click()");
        Assert.NotEqual(scale, await ReadAsync(browser, "document.querySelector('#percentage').textContent"));

        window.Resources["App.Background"] = Brushes.Black;
        window.Resources["App.Text"] = Brushes.White;
        await WaitForPageAsync(viewer, browser, "document.documentElement.style.colorScheme === 'dark'", token);

        viewer.Show(await GenerateAsync(CreateContent(ColumnDisplayEnum.None)), "table1");
        await WaitForPageAsync(viewer, browser, """
            document.querySelectorAll('[data-table-id]').length === 2 &&
            document.querySelector('#diagram svg').textContent.includes('Buyer') &&
            !document.querySelector('#diagram svg').textContent.includes('CustomerId')
            """, token);
        Assert.Equal("0", await ReadAsync(browser, "String(document.querySelectorAll('[data-column-id]').length)"));
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task KeysAppearBeforeNamesAndOptionalTypesAsync(bool showTypes) => InWindowAsync(async (window, token) =>
    {
        var content = CreateContent(ColumnDisplayEnum.All);
        var customers = content.Structure.Schemas.Single().Tables[0];
        customers.Columns[1].DataType = "nvarchar(50)";
        var factory = new EntityFactory();
        var active = factory.CreateColumn("Active", "bit", false);
        var price = factory.CreateColumn("Unit price", "decimal(10,2)", false);
        customers.Columns.Add(active);
        customers.Columns.Add(price);
        content.ColumnIds.Add(active, "table1.3");
        content.ColumnIds.Add(price, "table1.4");
        var diagram = await new DiagramGeneration().GenerateDiagramAsync(content.Structure, content.TableIds,
            content.ColumnIds, new DiagramOptions { ShowTypes = showTypes }, "{}");
        var viewer = await OpenAsync(window, diagram, token);
        var browser = Assert.IsType<WebView2CompositionControl>(viewer.Content);
        await WaitForPageAsync(viewer, browser, "document.querySelectorAll('#diagram .attribute-name').length === 5", token);
        var layout = await ReadAsync(browser, """
            [...document.querySelectorAll('#diagram [data-ast^="a:"]')].map(row =>
                [...row.querySelectorAll('text')].sort((a,b) => a.getBBox().x - b.getBBox().x)
                    .map(cell => cell.textContent).join('|')
            ).sort().join(';')
            """);
        Assert.Equal(showTypes
            ? "Active|bit;FK|CustomerId|int;Name|nvarchar(50);PK|Id|int;Unit price|decimal(10,2)"
            : "Active;FK|CustomerId;Name;PK|Id;Unit price", layout);
        Assert.Equal("0", await browser.ExecuteScriptAsync("document.querySelectorAll('#diagram .node .divider').length"));
        Assert.Equal("true", await browser.ExecuteScriptAsync("""
            getComputedStyle(document.querySelector('#diagram .row-rect-odd > rect')).fill !==
            getComputedStyle(document.querySelector('#diagram .row-rect-even > rect')).fill
            """));
    });

    [Fact]
    public Task InvalidInputShowsAnErrorAsync() => InWindowAsync(async (window, token) =>
    {
        var viewer = await OpenAsync(window, "not a diagram", token);
        while (viewer.Content is not TextBlock)
            await Task.Delay(50, token);

        Assert.StartsWith("The diagram could not be shown:", ((TextBlock)viewer.Content).Text);
    });

    private static IDiagramContent CreateContent(ColumnDisplayEnum display)
    {
        var factory = new EntityFactory();
        var id = factory.CreateColumn("Id", "int", false);
        var name = factory.CreateColumn("Name", "text", false);
        var owner = factory.CreateColumn("CustomerId", "int", false);
        var customers = factory.CreateTable("sales", "Customers", [id, name], factory.CreatePrimaryKey(null, [id]), []);
        var orders = factory.CreateTable("sales", "Orders", [owner], null,
            [factory.CreateForeignKey("Buyer", customers, [(owner, id)])]);
        var schema = factory.CreateSchema(null, "sales", [customers, orders], [], [], []);
        var service = new DiagramContentService(factory, new DatabaseExplorationService(), new ObjectDependencyService());
        return service.GetContent(factory.CreateDatabaseStructure([schema]), null, display,
            new HashSet<(string, string, string)> { ("sales", "Customers", "Name") });
    }

    private static Task<string> GenerateAsync(IDiagramContent content) =>
        new DiagramGeneration().GenerateDiagramAsync(content.Structure, content.TableIds, content.ColumnIds, new DiagramOptions(), "{}");

    private static async Task<DiagramViewer> OpenAsync(Window window, string diagram, CancellationToken token)
    {
        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "module.json"), token));
        var contribution = Assert.Single(manifest.RootElement.GetProperty("contributions").EnumerateArray());
        Assert.Equal("DiagramVisualization", contribution.GetProperty("type").GetString());
        Assert.Equal("mermaid", contribution.GetProperty("format").GetString());
        Assert.True(contribution.GetProperty("active").GetBoolean());
        var entry = Assert.Single(contribution.GetProperty("entryPoints").EnumerateArray());
        Assert.Equal("Wpf", entry.GetProperty("interface").GetString());
        var assembly = Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, entry.GetProperty("assembly").GetString()!));
        var type = assembly.GetType(entry.GetProperty("className").GetString()!, true)!;
        var contributionInstance = Assert.IsAssignableFrom<IDiagramVisualization>(Activator.CreateInstance(type));
        var viewer = Assert.IsType<DiagramViewer>(await contributionInstance.GetViewerAsync(diagram));
        window.Content = viewer;
        return viewer;
    }

    private static async Task WaitForPageAsync(DiagramViewer viewer, WebView2CompositionControl browser,
        string expression, CancellationToken token)
    {
        while (true)
        {
            if (viewer.Content is TextBlock error)
                Assert.Fail(error.Text);
            if (browser.CoreWebView2 is not null && await browser.ExecuteScriptAsync(expression) == "true")
                return;

            await Task.Delay(50, token);
        }
    }

    private static async Task<string?> ReadAsync(WebView2CompositionControl browser, string expression) =>
        JsonSerializer.Deserialize<string>(await browser.ExecuteScriptAsync(expression));

    // Run WebView2 with a dispatcher on its own STA thread, without activating the window.
    private static Task InWindowAsync(Func<Window, CancellationToken, Task> check)
    {
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var token = TestContext.Current.CancellationToken;
        var thread = new Thread(() =>
        {
            try
            {
                var dispatcher = Dispatcher.CurrentDispatcher;
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
                OfflineBrowser.DataFolder = Path.Combine(Path.GetTempPath(), "DezignBaillies.Tests.MermaidWPF");
                var window = new Window { Width = 900, Height = 600, Left = -5000, ShowActivated = false, ShowInTaskbar = false };
                try
                {
                    window.Show();
                    var task = check(window, token).WaitAsync(TimeSpan.FromSeconds(60), token);
                    var frame = new DispatcherFrame();
                    task.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
                    Dispatcher.PushFrame(frame);
                    task.GetAwaiter().GetResult();
                }
                finally
                {
                    (window.Content as IDisposable)?.Dispose();
                    window.Close();
                    dispatcher.InvokeShutdown();
                }
                finished.SetResult();
            }
            catch (Exception error)
            {
                finished.SetException(error);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return finished.Task;
    }
}
