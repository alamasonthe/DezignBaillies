using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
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
        Assert.Equal("1.2", await EvaluateAsync(browser, "String(view.scale)"));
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

    private static async Task<WebView2CompositionControl> ShowAsync(Window window, string diagram)
    {
        var viewer = await OpenAsync(window, diagram);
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
