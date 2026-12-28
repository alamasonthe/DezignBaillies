using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DezignBaillies.Contracts.Contributions;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace DrawIOWPF;

/// <summary>Shows a diagram, or the reason why it cannot be shown.</summary>
internal sealed class DiagramViewer : ContentControl, IExplorableViewer, IDisposable
{
    private CoreWebView2Environment _environment;
    private string _diagram;
    private bool _isReady;

    // This control draws like the rest of WPF, so the application can dim it and draw above it.
    // Its transparent background avoids a white flash before the page is ready.
    private WebView2CompositionControl _browser = new() { DefaultBackgroundColor = System.Drawing.Color.Transparent };

    internal DiagramViewer(CoreWebView2Environment environment, string diagram)
    {
        _environment = environment;
        _diagram = diagram;
        Focusable = false;
        Content = _browser;

        // These properties follow the theme of the application, even when it changes.
        SetResourceReference(BackgroundProperty, "App.Background");
        SetResourceReference(ForegroundProperty, "App.Text");
        SetResourceReference(BorderBrushProperty, "App.Border");
        Loaded += OpenAsync;
    }

    public IList<string> ClickableTables { get; set; } = [];

    public event Action<string>? TableClicked;

    public void Show(string diagram, string tableId)
    {
        _diagram = diagram;
        SendDiagram(tableId);
    }

    public void Dispose()
    {
        Content = null;
        _browser.Dispose();
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == BackgroundProperty || e.Property == ForegroundProperty || e.Property == BorderBrushProperty)
            SendTheme();
    }

    private void SendTheme()
    {
        // The browser is not available before its creation, nor after an error.
        if (Content != _browser || _browser.CoreWebView2 is not { } browser)
            return;

        browser.PostWebMessageAsJson(PageTheme.CreateMessage(GetColor(Background, Colors.White),
            GetColor(Foreground, Colors.Black), GetColor(BorderBrush, Colors.Gray)));
    }

    // The first line is the table that stays in place, the second one the clickable tables, and the rest is the diagram.
    // Before the page is ready, the last diagram waits. After an error, the message stays.
    private void SendDiagram(string? tableId)
    {
        if (_isReady && Content == _browser)
            _browser.CoreWebView2.PostWebMessageAsString($"{tableId}\n{string.Join('\t', ClickableTables)}\n{_diagram}");
    }

    private static Color GetColor(Brush? brush, Color defaultColor) => (brush as SolidColorBrush)?.Color ?? defaultColor;

    private async void OpenAsync(object sender, RoutedEventArgs e)
    {
        Loaded -= OpenAsync;
        try
        {
            await _browser.EnsureCoreWebView2Async(_environment);
            OfflineBrowser.Restrict(_browser.CoreWebView2);
            _browser.CoreWebView2.WebMessageReceived += ReceiveMessage;
            _browser.CoreWebView2.ProcessFailed += StopAfterFailure;
            _browser.CoreWebView2.Navigate(OfflineBrowser.Address + "index.html");
        }
        catch (Exception error)
        {
            ShowError(error.Message);
        }
    }

    // The page sends "ready" when it can receive the theme and the diagram, "clicked" with the id of a table,
    // or "failed" with a reason. Any other message is ignored.
    private void ReceiveMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        var message = e.TryGetWebMessageAsString().Split(' ', 2);
        switch (message)
        {
            case ["ready"]:
                _isReady = true;
                SendTheme();
                SendDiagram(null);
                break;

            // Only the tables announced to the page are accepted.
            case ["clicked", var id] when ClickableTables.Contains(id):
                TableClicked?.Invoke(id);
                break;

            case ["failed", var reason]:
                ShowError(reason);
                break;
        }
    }

    // Other failures, such as a slow page, are temporary.
    private void StopAfterFailure(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited
            or CoreWebView2ProcessFailedKind.RenderProcessExited)
            ShowError("The viewer stopped working.");
    }

    private void ShowError(string message)
    {
        Dispose();
        Content = new TextBlock
        {
            Text = $"The diagram could not be shown: {message}",
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
    }
}
