using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DezignBaillies.Contracts.Diagrams;
using DrawIOWPF;
using Microsoft.Web.WebView2.Wpf;
using Xunit;

namespace Unit;

/// <summary>Uses the real browser, in a window outside the screen.</summary>
[Trait("Nature", "Unit")]
public class DiagramViewerTests
{
    [Fact]
    public void DiagramIsDrawnAndFitsTheWindow() => Run(async window =>
    {
        var browser = await ShowAsync(window, CreateDiagram("Orders"));

        Assert.Equal("Orders", await EvaluateAsync(browser, "document.querySelector('#diagram svg').textContent.trim()"));
        Assert.Equal("1", await EvaluateAsync(browser, "String(view.scale)"));

        await EvaluateAsync(browser, "document.getElementById('zoomIn').click()");
        Assert.Equal("1.2 120%", await EvaluateAsync(browser, "view.scale + ' ' + document.getElementById('percentage').textContent"));
        await EvaluateAsync(browser, "document.getElementById('fit').click()");
        Assert.Equal("1", await EvaluateAsync(browser, "String(view.scale)"));
    });

    [Theory]
    [InlineData("")]
    [InlineData("html=1;")]
    public void CodeInATableNameNeverRuns(string style) => Run(async window =>
    {
        var name = "<img src=x onerror=\"window.hacked=1\"><script>window.hacked=1</script>";
        var browser = await ShowAsync(window, CreateDiagram(name, style));

        await Task.Delay(500);
        Assert.Equal("undefined", await EvaluateAsync(browser, "typeof window.hacked"));
        if (style.Length == 0)
            Assert.Equal(name, await EvaluateAsync(browser, "document.querySelector('#diagram svg').textContent.trim()"));
    });

    [Fact]
    public void NothingLeavesThePage() => Run(async window =>
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var address = $"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/";
        var browser = await ShowAsync(window, CreateDiagram("Orders"));

        await EvaluateAsync(browser, $$"""
            new Image().src = '{{address}}image';
            fetch('{{address}}fetch').catch(() => {});
            window.open('{{address}}window');
            document.body.append(Object.assign(document.createElement('iframe'), { src: '{{address}}frame' }));
            location.href = '{{address}}page';
            """);
        await Task.Delay(1500);

        Assert.False(server.Pending());
        Assert.StartsWith(OfflineBrowser.Address, browser.Source.AbsoluteUri);
    });

    [Fact]
    public void PageHasNoNetworkEvenWithoutRestrictions() => Run(async window =>
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        using var browser = new WebView2CompositionControl();
        window.Content = browser;

        await browser.EnsureCoreWebView2Async(await OfflineBrowser.CreateEnvironmentAsync());
        var finished = new TaskCompletionSource<bool>();
        browser.NavigationCompleted += (_, e) => finished.TrySetResult(e.IsSuccess);
        browser.CoreWebView2.Navigate($"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/");

        Assert.False(await finished.Task.WaitAsync(TimeSpan.FromSeconds(20)));
        Assert.False(server.Pending());
    });

    [Fact]
    public void ThemeChangesWithoutDrawingAgain() => Run(async window =>
    {
        SetTheme(window, Colors.White, Colors.Black);
        var browser = await ShowAsync(window, CreateDiagram("Orders"));
        Assert.Equal("light", await EvaluateAsync(browser, "document.documentElement.style.colorScheme"));
        var lightText = await EvaluateAsync(browser, GetTextColor);

        await EvaluateAsync(browser, "zoom(2); window.firstDrawing = drawing;");
        var position = await EvaluateAsync(browser, "drawing.getAttribute('viewBox')");
        SetTheme(window, Colors.Black, Colors.White);
        while (await EvaluateAsync(browser, "document.documentElement.style.colorScheme") != "dark")
            await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.Equal("rgb(0, 0, 0)", await EvaluateAsync(browser, "getComputedStyle(document.body).backgroundColor"));
        Assert.NotEqual(lightText, await EvaluateAsync(browser, GetTextColor));
        Assert.Equal(position, await EvaluateAsync(browser, "drawing.getAttribute('viewBox')"));
        Assert.Equal("true", await EvaluateAsync(browser, "String(document.querySelector('#diagram svg') === window.firstDrawing)"));
    });

    private static string GetTextColor { get; set; } = "getComputedStyle(document.querySelector('#diagram svg text')).fill";

    private static void SetTheme(Window window, Color background, Color text)
    {
        window.Resources["App.Background"] = new SolidColorBrush(background);
        window.Resources["App.Text"] = new SolidColorBrush(text);
    }

    [Fact]
    public void ClickedTableIsReportedAndADragOnlyMovesTheDiagram() => Run(async window =>
    {
        var browser = await ShowAsync(window, CreateTables(("a", 0, 0), ("b", 300, 0)), "a");
        var clicks = new List<string>();
        ((DiagramViewer)window.Content).TableClicked += clicks.Add;
        var (x, y) = await GetCenterAsync(browser, "a");

        await MoveAsync(browser, x, y, false);
        Assert.Equal("1 pointer", await EvaluateAsync(browser, "document.querySelectorAll('.hovered').length + ' ' + getComputedStyle(container).cursor"));

        await PressAsync(browser, x, y);
        await MoveAsync(browser, x + 30, y + 10, true);
        await MoveAsync(browser, x + 60, y + 20, true);
        await ReleaseAsync(browser, x + 60, y + 20);
        var moved = await GetCenterAsync(browser, "a");
        Assert.Equal((x + 60, y + 20), (Math.Round(moved.X, 3), Math.Round(moved.Y, 3)));

        // A very small movement is still a click. The other table is not clickable.
        var other = await GetCenterAsync(browser, "b");
        await PressAsync(browser, other.X, other.Y);
        await ReleaseAsync(browser, other.X, other.Y);
        await PressAsync(browser, moved.X, moved.Y);
        await MoveAsync(browser, moved.X + 2, moved.Y, true);
        await ReleaseAsync(browser, moved.X + 2, moved.Y);
        await EvaluateAsync(browser, "host.postMessage('clicked b'); host.postMessage('clicked'); host.postMessage('other a');");
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(["a"], clicks);
    });

    [Fact]
    public void ClickedTableStaysInPlaceWhenTheDiagramIsReplaced() => Run(async window =>
    {
        var browser = await ShowAsync(window, CreateTables(("a", 0, 0), ("b", 300, 0)), "a");
        await EvaluateAsync(browser, "zoom(1.5)");
        var center = await GetCenterAsync(browser, "b");
        var viewer = (DiagramViewer)window.Content;

        viewer.ClickableTables = ["c"];
        viewer.Show(CreateTables(("a", 0, 500), ("c", 0, 0), ("b", 900, 700)), "b");
        while (await EvaluateAsync(browser, "String(tables.has('c'))") != "true")
            await Task.Delay(50, TestContext.Current.CancellationToken);

        var after = await GetCenterAsync(browser, "b");
        Assert.Equal((center.X, center.Y), (after.X, after.Y), (first, second) => Math.Abs(first.X - second.X) < 0.01 && Math.Abs(first.Y - second.Y) < 0.01);
        Assert.Equal("1.5 1 1", await EvaluateAsync(browser,
            "[view.scale, document.querySelectorAll('.added').length, document.querySelectorAll('#diagram svg').length].join(' ')"));

        // The highlight disappears by itself.
        await Task.Delay(3500, TestContext.Current.CancellationToken);
        Assert.Equal("0", await EvaluateAsync(browser, "String(document.querySelectorAll('.added').length)"));
    });

    [Fact]
    public void AddedTableIsVisibleAndTheOthersStayInPlace() => Run(async window =>
    {
        var browser = await ShowAsync(window, CreateTables(("a", 0, 0), ("b", 300, 0)), "a");
        var viewer = (DiagramViewer)window.Content;
        var center = await GetCenterAsync(browser, "b");
        var scale = await EvaluateAsync(browser, "String(view.scale)");

        // The new table is inside the window: nothing moves.
        await ShowNextAsync(CreateTables(("a", 0, 100), ("b", 300, 100), ("c", 300, 160)), "c", true);
        Assert.Equal(center, await GetCenterAsync(browser, "b"));

        // A far table is brought into view, with the same zoom.
        await ShowNextAsync(CreateTables(("a", 0, 0), ("b", 300, 0), ("c", 300, 60), ("d", 5000, 4000)), "d", true);
        Assert.Equal("true", await EvaluateAsync(browser, """
            (t => String(t.x >= view.left && t.y >= view.top && t.x + t.width <= view.left + container.clientWidth / view.scale
                && t.y + t.height <= view.top + container.clientHeight / view.scale))(tables.get('d'))
            """));
        Assert.Equal(scale, await EvaluateAsync(browser, "String(view.scale)"));

        // A removed table does not move the ones that remain.
        var last = await GetCenterAsync(browser, "d");
        await ShowNextAsync(CreateTables(("a", 0, 0), ("b", 300, 0), ("d", 700, 0)), "c", false);
        Assert.Equal(last, await GetCenterAsync(browser, "d"));

        async Task ShowNextAsync(string diagram, string changed, bool isAdded)
        {
            viewer.Show(diagram, changed);
            while (await EvaluateAsync(browser, $"String(tables.has('{changed}'))") != (isAdded ? "true" : "false"))
                await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    });

    [Fact]
    public void TableIsDraggedOnlyWhileAListIsComposed() => Run(async window =>
    {
        var browser = await ShowAsync(window, CreateTables(("a", 0, 0), ("b", 300, 0)), "a");
        var viewer = (DiagramViewer)window.Content;
        var (clicked, dragged) = (new List<string>(), new List<string>());
        viewer.TableClicked += clicked.Add;
        viewer.TableDragged += dragged.Add;
        await EvaluateAsync(browser, "host.postMessage('dragged a')");

        viewer.SelectedTables = ["b", "unknown"];
        while (await EvaluateAsync(browser, "String(document.querySelectorAll('.selected').length)") != "1")
            await Task.Delay(50, TestContext.Current.CancellationToken);

        // The table is given to the application and the diagram does not move, even for a table without reaction to a click.
        var (x, y) = await GetCenterAsync(browser, "b");
        await PressAsync(browser, x, y);
        await MoveAsync(browser, x + 30, y + 10, true);
        await MoveAsync(browser, x + 60, y + 20, true);
        await ReleaseAsync(browser, x + 60, y + 20);
        Assert.Equal((x, y), await GetCenterAsync(browser, "b"));

        // The browser would drag a selected text by itself, at the next press on it.
        Assert.Equal("", await EvaluateAsync(browser, "getSelection().toString()"));

        // The background still moves the diagram, and a click still explores.
        await PressAsync(browser, 5, 5);
        await MoveAsync(browser, 25, 15, true);
        await MoveAsync(browser, 45, 25, true);
        await ReleaseAsync(browser, 45, 25);
        var moved = await GetCenterAsync(browser, "b");
        Assert.Equal((Math.Round(x + 40, 3), Math.Round(y + 20, 3)), (Math.Round(moved.X, 3), Math.Round(moved.Y, 3)));
        var first = await GetCenterAsync(browser, "a");
        await PressAsync(browser, first.X, first.Y);
        await ReleaseAsync(browser, first.X, first.Y);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(["b"], dragged);
        Assert.Equal(["a"], clicked);

        // The outline follows a new diagram, then disappears with the list.
        viewer.Show(CreateTables(("a", 0, 0), ("b", 0, 200), ("c", 0, 400)), "a");
        while (await EvaluateAsync(browser, "String(tables.has('c'))") != "true")
            await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal("196", await EvaluateAsync(browser, "String(Number(document.querySelector('.selected').getAttribute('y')) - tables.get('a').y)"));
        viewer.SelectedTables = null;
        while (await EvaluateAsync(browser, "String(document.querySelectorAll('.selected').length)") != "0")
            await Task.Delay(50, TestContext.Current.CancellationToken);
    });

    [Fact]
    public void StarReactsInsteadOfItsTableAndFollowsTheDiagram() => Run(async window =>
    {
        var browser = await ShowAsync(window, CreateRows(0), "a");
        var viewer = (DiagramViewer)window.Content;
        var (tables, stars) = (new List<string>(), new List<string>());
        viewer.TableClicked += tables.Add;
        viewer.MarkClicked += (mark, id) => stars.Add(mark == DiagramColumnMarkEnum.Favorite ? id : $"{mark} {id}");
        Assert.Equal("", await GetStarsAsync());

        var favorites = new Dictionary<string, bool> { ["a.1"] = false, ["a.2"] = true, ["missing"] = true };
        viewer.ColumnMarks = new Dictionary<DiagramColumnMarkEnum, IDictionary<string, bool>> { [DiagramColumnMarkEnum.Favorite] = favorites };
        await WaitForStarsAsync("mark,Add to the favorites mark marked,Remove from the favorites");

        // The first star is at the end of the first row. The rest of the row still belongs to the table.
        await MoveAsync(browser, await GetXAsync(108), await GetYAsync(13), false);
        Assert.Equal("0 pointer", await EvaluateAsync(browser, "document.querySelectorAll('.hovered').length + ' ' + getComputedStyle(container).cursor"));
        await ClickAsync(108, 13);
        await ClickAsync(108, 39);
        await ClickAsync(60, 13);

        // A drag that starts on a star moves the diagram.
        var x = await GetXAsync(108);
        await PressAsync(browser, x, await GetYAsync(13));
        await MoveAsync(browser, x + 30, await GetYAsync(13), true);
        await MoveAsync(browser, x + 60, await GetYAsync(13), true);
        await ReleaseAsync(browser, x + 60, await GetYAsync(13));
        Assert.Equal(Math.Round(x + 60, 3), Math.Round(await GetXAsync(108), 3));

        await EvaluateAsync(browser, "host.postMessage('marked Favorite missing'); host.postMessage('marked Favorite other'); host.postMessage('marked PerspectiveFavorite a.1'); host.postMessage('marked Other a.1'); host.postMessage('marked');");
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(["a.1", "a.2", "missing"], stars);
        Assert.Equal(["a"], tables);

        // Too small, a star is hidden and its place belongs to the table.
        await EvaluateAsync(browser, "zoom(0.2)");
        Assert.Equal("none", await EvaluateAsync(browser, "getComputedStyle(document.querySelector('.mark')).display"));
        await ClickAsync(108, 13);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(["a", "a"], tables);
        await EvaluateAsync(browser, "zoom(5)");

        // The stars follow a new diagram, then disappear.
        viewer.Show(CreateRows(200), "a");
        while (await EvaluateAsync(browser, "String(tables.get('a').y)") != "200")
            await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal("true", await EvaluateAsync(browser, "String(document.querySelector('.mark').getBBox().y > 200)"));

        // The other kind is on the left of the first one, or takes its place when it is alone.
        viewer.ColumnMarks = new Dictionary<DiagramColumnMarkEnum, IDictionary<string, bool>>
        {
            [DiagramColumnMarkEnum.Favorite] = favorites,
            [DiagramColumnMarkEnum.PerspectiveFavorite] = new Dictionary<string, bool> { ["a.2"] = true }
        };
        await WaitForStarsAsync("mark,Add to the favorites mark marked,Remove from the favorites mark marked,Remove from the favorites of the perspective");
        stars.Clear();
        await ClickAsync(84, 239);
        await ClickAsync(108, 239);
        await ClickAsync(84, 213);
        viewer.ColumnMarks = new Dictionary<DiagramColumnMarkEnum, IDictionary<string, bool>>
        {
            [DiagramColumnMarkEnum.PerspectiveFavorite] = new Dictionary<string, bool> { ["a.2"] = false }
        };
        await WaitForStarsAsync("mark,Add to the favorites of the perspective");
        await ClickAsync(108, 239);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(["PerspectiveFavorite a.2", "a.2", "PerspectiveFavorite a.2"], stars);
        Assert.Equal(["a", "a", "a"], tables);
        viewer.ColumnMarks = new Dictionary<DiagramColumnMarkEnum, IDictionary<string, bool>>();
        await WaitForStarsAsync("");

        Task<string?> GetStarsAsync() => EvaluateAsync(browser,
            "[...document.querySelectorAll('.mark')].map(star => star.getAttribute('class') + ',' + star.textContent).join(' ')");
        async Task WaitForStarsAsync(string expected)
        {
            while (await GetStarsAsync() != expected)
                await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        async Task<double> GetXAsync(double x) => double.Parse((await EvaluateAsync(browser, FormattableString.Invariant($"String(({x} - view.left) * view.scale)")))!, CultureInfo.InvariantCulture);
        async Task<double> GetYAsync(double y) => double.Parse((await EvaluateAsync(browser, FormattableString.Invariant($"String(({y} - view.top) * view.scale)")))!, CultureInfo.InvariantCulture);
        async Task ClickAsync(double x, double y)
        {
            await PressAsync(browser, await GetXAsync(x), await GetYAsync(y));
            await ReleaseAsync(browser, await GetXAsync(x), await GetYAsync(y));
        }
    });

    // A table with two rows of 26 pixels.
    private static string CreateRows(int y) => $"""
        <mxfile><diagram><mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
        <mxCell id="a" value="" vertex="1" parent="1"><mxGeometry y="{y}" width="120" height="52" as="geometry"/></mxCell>
        <mxCell id="a.1" value="Id" vertex="1" parent="a"><mxGeometry width="120" height="26" as="geometry"/></mxCell>
        <mxCell id="a.2" value="Name" vertex="1" parent="a"><mxGeometry y="26" width="120" height="26" as="geometry"/></mxCell>
        </root></mxGraphModel></diagram></mxfile>
        """;

    private static string CreateTables(params (string Id, int X, int Y)[] tables) => $"""
        <mxfile><diagram><mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
        {string.Concat(tables.Select(table => $"""<mxCell id="{table.Id}" value="{table.Id}" vertex="1" parent="1"><mxGeometry x="{table.X}" y="{table.Y}" width="120" height="40" as="geometry"/></mxCell>"""))}
        </root></mxGraphModel></diagram></mxfile>
        """;

    private static async Task<(double X, double Y)> GetCenterAsync(WebView2CompositionControl browser, string id)
    {
        var text = await EvaluateAsync(browser, $"(t => [(t.x + 60 - view.left) * view.scale, (t.y + 20 - view.top) * view.scale].join(' '))(tables.get('{id}'))");
        var values = text!.Split(' ').Select(value => double.Parse(value, CultureInfo.InvariantCulture)).ToList();
        return (values[0], values[1]);
    }

    private static Task PressAsync(WebView2CompositionControl browser, double x, double y) => SendMouseAsync(browser, "mousePressed", x, y, true);
    private static Task ReleaseAsync(WebView2CompositionControl browser, double x, double y) => SendMouseAsync(browser, "mouseReleased", x, y, false);
    private static Task MoveAsync(WebView2CompositionControl browser, double x, double y, bool isPressed) => SendMouseAsync(browser, "mouseMoved", x, y, isPressed);

    // The page receives real mouse events, without moving the mouse of the computer.
    private static Task SendMouseAsync(WebView2CompositionControl browser, string type, double x, double y, bool isPressed) =>
        browser.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", JsonSerializer.Serialize(new
        {
            type, x, y, button = isPressed || type == "mouseReleased" ? "left" : "none", buttons = isPressed ? 1 : 0, clickCount = type == "mouseMoved" ? 0 : 1
        }));

    [Theory]
    [InlineData("not a diagram")]
    [InlineData("<mxfile/>")]
    public void InvalidDiagramIsExplained(string diagram) => Run(async window =>
    {
        var viewer = await OpenAsync(window, diagram);
        await WaitAsync(() => viewer.Content is TextBlock);
        Assert.Equal("The diagram could not be shown: The diagram file is not valid.", ((TextBlock)viewer.Content).Text);
    });

    [Fact]
    public void ViewerCanBeClosedAtAnyTime() => Run(async window =>
    {
        var viewer = await OpenAsync(window, CreateDiagram("Orders"));
        viewer.Dispose();
        viewer.Dispose();
        await ShowAsync(window, CreateDiagram("Customers"));
    });

    private static string CreateDiagram(string name, string style = "") => $"""
        <mxfile><diagram><mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
        <mxCell id="2" value="{SecurityElement.Escape(name)}" style="{style}" vertex="1" parent="1">
        <mxGeometry width="120" height="40" as="geometry"/></mxCell></root></mxGraphModel></diagram></mxfile>
        """;

    private static async Task<DiagramViewer> OpenAsync(Window window, string diagram)
    {
        var viewer = Assert.IsType<DiagramViewer>(await new DiagramVisualization().GetViewerAsync(diagram));
        window.Content = viewer;
        return viewer;
    }

    private static async Task<WebView2CompositionControl> ShowAsync(Window window, string diagram, params string[] clickableTables)
    {
        var viewer = await OpenAsync(window, diagram);
        viewer.ClickableTables = clickableTables;
        var browser = Assert.IsType<WebView2CompositionControl>(viewer.Content);
        await WaitAsync(() => browser.CoreWebView2 is not null);
        // The browser starts with an empty page, which does not contain the diagram.
        while (await EvaluateAsync(browser, "String(document.getElementById('diagram') !== null && !document.getElementById('progress'))") != "true")
            await Task.Delay(50, TestContext.Current.CancellationToken);

        return browser;
    }

    private static async Task<string?> EvaluateAsync(WebView2CompositionControl browser, string script)
    {
        var result = await browser.ExecuteScriptAsync(script);
        return result.StartsWith('"') ? JsonSerializer.Deserialize<string>(result) : null;
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        while (!condition())
            await Task.Delay(50, TestContext.Current.CancellationToken);
    }

    private static void Run(Func<Window, Task> check)
    {
        Task? task = null;
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            OfflineBrowser.DataFolder = Path.Combine(Path.GetTempPath(), "DezignBaillies.Tests.DrawIOWPF");
            var window = new Window { Width = 800, Height = 600, Left = -5000, ShowActivated = false, ShowInTaskbar = false };
            window.Show();

            task = check(window).WaitAsync(TimeSpan.FromSeconds(40));
            var frame = new DispatcherFrame();
            task.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
            Dispatcher.PushFrame(frame);

            (window.Content as IDisposable)?.Dispose();
            window.Close();
            Dispatcher.CurrentDispatcher.InvokeShutdown();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        task!.GetAwaiter().GetResult();
    }
}
