using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace DrawIOWPF;

/// <summary>Shows one diagram, or the reason why it cannot be shown.</summary>
internal sealed class DiagramViewer : ContentControl, IDisposable
{
    private CoreWebView2Environment _environment;
    private string _diagram;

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

    // The page sends "ready" when it can receive the theme and the diagram, then "shown" or the reason of a failure.
    private void ReceiveMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        var message = e.TryGetWebMessageAsString();
        if (message == "ready")
        {
            SendTheme();
            _browser.CoreWebView2.PostWebMessageAsString(_diagram);
        }
        else if (message != "shown")
        {
            ShowError(message);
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
