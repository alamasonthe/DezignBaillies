using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DezignBaillies.Contracts.Diagrams;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace MermaidWPF;

/// <summary>Shows a diagram, or the reason why it cannot be shown.</summary>
internal sealed class DiagramViewer : ContentControl, IExplorableViewer, IMarkableViewer, IDisposable
{
    private CoreWebView2Environment _environment;
    private string _diagram;
    private bool _isReady;
    private bool _isDisposed;
    private IList<string>? _selectedTables;
    private IDictionary<DiagramColumnMarkEnum, IDictionary<string, bool>> _columnMarks = new Dictionary<DiagramColumnMarkEnum, IDictionary<string, bool>>();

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
        SetResourceReference(PageBackgroundProperty, "App.Background");
        SetResourceReference(PageTextProperty, "App.Text");
        SetResourceReference(PageBorderProperty, "App.Border");
        SetResourceReference(AccentProperty, "App.Accent");
        SetResourceReference(SurfaceProperty, "App.Surface");
        SetResourceReference(ControlBorderProperty, "App.ControlBorder");
        SetResourceReference(HoverProperty, "App.Hover");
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

    public IDictionary<DiagramColumnMarkEnum, IDictionary<string, bool>> ColumnMarks
    {
        get => _columnMarks;
        set
        {
            _columnMarks = value;
            SendMarks();
        }
    }

    public event Action<DiagramColumnMarkEnum, string>? MarkClicked;

    // The colors of the page, not the ones of this control.
    private static DependencyProperty PageBackgroundProperty { get; set; } =
        DependencyProperty.Register("PageBackground", typeof(Brush), typeof(DiagramViewer));

    private static DependencyProperty PageTextProperty { get; set; } =
        DependencyProperty.Register("PageText", typeof(Brush), typeof(DiagramViewer));

    private static DependencyProperty PageBorderProperty { get; set; } =
        DependencyProperty.Register("PageBorder", typeof(Brush), typeof(DiagramViewer));

    private static DependencyProperty AccentProperty { get; set; } =
        DependencyProperty.Register("Accent", typeof(Brush), typeof(DiagramViewer));

    // The three colors of the zoom buttons.
    private static DependencyProperty SurfaceProperty { get; set; } =
        DependencyProperty.Register("Surface", typeof(Brush), typeof(DiagramViewer));

    private static DependencyProperty ControlBorderProperty { get; set; } =
        DependencyProperty.Register("ControlBorder", typeof(Brush), typeof(DiagramViewer));

    private static DependencyProperty HoverProperty { get; set; } =
        DependencyProperty.Register("Hover", typeof(Brush), typeof(DiagramViewer));

    public void Show(string diagram, string tableId)
    {
        _diagram = diagram;
        SendDiagram(tableId);
    }

    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        Loaded -= OpenAsync;
        Content = null;
        _browser.Dispose();
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == PageBackgroundProperty || e.Property == PageTextProperty || e.Property == PageBorderProperty
            || e.Property == AccentProperty || e.Property == SurfaceProperty || e.Property == ControlBorderProperty || e.Property == HoverProperty)
            SendTheme();
    }

    private void SendTheme()
    {
        // The browser is not available before its creation, nor after an error.
        if (!_isReady || _isDisposed || _browser.CoreWebView2 is not { } browser)
            return;

        browser.PostWebMessageAsJson(PageTheme.CreateMessage(GetColor((Brush?)GetValue(PageBackgroundProperty), Colors.White),
            GetColor((Brush?)GetValue(PageTextProperty), Colors.Black), GetColor((Brush?)GetValue(PageBorderProperty), Colors.Gray),
            GetColor((Brush?)GetValue(AccentProperty), Colors.RoyalBlue), GetColor((Brush?)GetValue(SurfaceProperty), Colors.White),
            GetColor((Brush?)GetValue(ControlBorderProperty), Colors.Gray), GetColor((Brush?)GetValue(HoverProperty), Colors.LightGray)));
    }

    // After the first line, one line for the table that stays in place, one for the clickable tables, then the diagram.
    private void SendDiagram(string? tableId) => Send($"diagram\n{tableId}\n{string.Join('\t', ClickableTables)}\n{_diagram}");

    // Without second line, no list is being composed.
    private void SendSelection() =>
        Send(SelectedTables is null ? "selection" : $"selection\n{string.Join('\t', SelectedTables)}");

    // After the first line, one line for each mark: its kind, the id of its column, then 1 when the column is marked.
    private void SendMarks() =>
        Send(string.Join('\n', ColumnMarks.SelectMany(kind => kind.Value, (kind, column) => $"{kind.Key}\t{column.Key}\t{(column.Value ? 1 : 0)}").Prepend("marks")));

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
            if (_isDisposed)
                return;

            var browser = _browser.CoreWebView2;
            OfflineBrowser.Restrict(browser);
            browser.WebMessageReceived += ReceiveMessage;
            browser.ProcessFailed += StopAfterFailure;
            browser.NavigationCompleted += CheckPage;
            browser.Navigate(OfflineBrowser.Address + "index.html");
        }
        catch (Exception error)
        {
            ShowError(error.Message);
        }
    }

    private void CheckPage(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
            Dispatcher.BeginInvoke(() => ShowError("The offline Mermaid page could not be loaded."));
    }

    // The page sends "ready" when it can receive the theme and the diagram, "clicked" or "dragged"
    // with the id of a table, "marked" with the kind of a mark and the id of its column, or "failed" with a reason. Any other message is ignored.
    private void ReceiveMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_isDisposed || e.Source != OfflineBrowser.Address + "index.html"
            || !e.WebMessageAsJson.StartsWith('"'))
            return;

        var message = e.TryGetWebMessageAsString().Split(' ', 2);
        switch (message)
        {
            case ["ready"]:
                _isReady = true;
                SendTheme();
                SendSelection();
                SendMarks();
                SendDiagram(null);
                break;

            // Only the tables announced to the page are accepted.
            case ["clicked", var id] when ClickableTables.Contains(id):
                TableClicked?.Invoke(id);
                break;

            case ["marked", var mark] when mark.Split(' ', 2) is [var kind, var id] && Enum.TryParse<DiagramColumnMarkEnum>(kind, out var value)
                && ColumnMarks.TryGetValue(value, out var columns) && columns.ContainsKey(id):
                MarkClicked?.Invoke(value, id);
                break;

            // The browser does not support a drag and drop inside its events, so it starts just after.
            case ["dragged", var id] when SelectedTables is not null:
                Dispatcher.BeginInvoke(() =>
                {
                    if (!_isDisposed && SelectedTables is not null)
                        TableDragged?.Invoke(id);
                });
                break;

            case ["failed", var reason]:
                Dispatcher.BeginInvoke(() => ShowError(reason));
                break;
        }
    }

    // Other failures, such as a slow page, are temporary.
    private void StopAfterFailure(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited
            or CoreWebView2ProcessFailedKind.RenderProcessExited)
            Dispatcher.BeginInvoke(() => ShowError("The viewer stopped working."));
    }

    private void ShowError(string message)
    {
        if (_isDisposed)
            return;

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
