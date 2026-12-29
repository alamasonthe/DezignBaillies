using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DezignBaillies.Contracts.Contributions;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace DrawIOWPF;

/// <summary>Shows a diagram, or the reason why it cannot be shown.</summary>
internal sealed class DiagramViewer : ContentControl, IExplorableViewer, IFavoriteViewer, IDisposable
{
    private CoreWebView2Environment _environment;
    private string _diagram;
    private bool _isReady;
    private IList<string>? _selectedTables;
    private IDictionary<string, bool>? _favoriteColumns;

    // This control draws like the rest of WPF, so the application can dim it and draw above it.
    // Its transparent background avoids a white flash before the page is ready. Nothing can be dropped into the page.
    private WebView2CompositionControl _browser = new()
    {
        DefaultBackgroundColor = System.Drawing.Color.Transparent,
        AllowExternalDrop = false
    };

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
        SetResourceReference(AccentProperty, "App.Accent");
        Loaded += OpenAsync;
    }

    public IList<string> ClickableTables { get; set; } = [];

    public event Action<string>? TableClicked;

    public IList<string>? SelectedTables
    {
        get => _selectedTables;
        set
        {
            _selectedTables = value;
            SendSelection();
        }
    }

    public event Action<string>? TableDragged;

    public IDictionary<string, bool>? FavoriteColumns
    {
        get => _favoriteColumns;
        set
        {
            _favoriteColumns = value;
            SendFavorites();
        }
    }

    public event Action<string>? FavoriteClicked;

    private static DependencyProperty AccentProperty { get; set; } =
        DependencyProperty.Register("Accent", typeof(Brush), typeof(DiagramViewer));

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
        if (e.Property == BackgroundProperty || e.Property == ForegroundProperty || e.Property == BorderBrushProperty
            || e.Property == AccentProperty)
            SendTheme();
    }

    private void SendTheme()
    {
        // The browser is not available before its creation, nor after an error.
        if (Content != _browser || _browser.CoreWebView2 is not { } browser)
            return;

        browser.PostWebMessageAsJson(PageTheme.CreateMessage(GetColor(Background, Colors.White),
            GetColor(Foreground, Colors.Black), GetColor(BorderBrush, Colors.Gray),
            GetColor((Brush?)GetValue(AccentProperty), Colors.RoyalBlue)));
    }

    // After the first line, one line for the table that stays in place, one for the clickable tables, then the diagram.
    private void SendDiagram(string? tableId) => Send($"diagram\n{tableId}\n{string.Join('\t', ClickableTables)}\n{_diagram}");

    // Without second line, no list is being composed.
    private void SendSelection() =>
        Send(SelectedTables is null ? "selection" : $"selection\n{string.Join('\t', SelectedTables)}");

    // After the first line, one line for each column that has a star: its id, then 1 for a favorite.
    private void SendFavorites() =>
        Send(string.Join('\n', (FavoriteColumns ?? new Dictionary<string, bool>()).Select(item => $"{item.Key}\t{(item.Value ? 1 : 0)}").Prepend("favorites")));

    // Before the page is ready, the last values wait. After an error, the message stays.
    private void Send(string message)
    {
        if (_isReady && Content == _browser)
            _browser.CoreWebView2.PostWebMessageAsString(message);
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

    // The page sends "ready" when it can receive the theme and the diagram, "clicked" or "dragged"
    // with the id of a table, "favorite" with the id of a column, or "failed" with a reason. Any other message is ignored.
    private void ReceiveMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        var message = e.TryGetWebMessageAsString().Split(' ', 2);
        switch (message)
        {
            case ["ready"]:
                _isReady = true;
                SendTheme();
                SendSelection();
                SendFavorites();
                SendDiagram(null);
                break;

            // Only the tables announced to the page are accepted.
            case ["clicked", var id] when ClickableTables.Contains(id):
                TableClicked?.Invoke(id);
                break;

            case ["favorite", var id] when FavoriteColumns?.ContainsKey(id) == true:
                FavoriteClicked?.Invoke(id);
                break;

            // The browser does not support a drag and drop inside its events, so it starts just after.
            case ["dragged", var id] when SelectedTables is not null:
                Dispatcher.BeginInvoke(() => TableDragged?.Invoke(id));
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
