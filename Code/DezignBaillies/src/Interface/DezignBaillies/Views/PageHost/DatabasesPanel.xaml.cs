using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DezignBaillies.Dtos;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Databases;

namespace DezignBaillies.Views.PageHost;

/// <summary>Shows all the saved databases, with a search. It is opened from the title bar.</summary>
public partial class DatabasesPanel : UserControl
{
    private IList<DatabaseItemViewModel> _items = [];
    private string? _error;
    private bool _isLoaded;
    private bool _keepsTypes;
    private DispatcherTimer _typesTimer = new() { Interval = TimeSpan.FromMilliseconds(SystemParameters.MenuShowDelay) };

    public event Action<DatabaseItemViewModel>? Opened;
    public event Action<DatabaseItemViewModel>? StructureRequested;
    public event Action<DatabaseItemViewModel>? EditRequested;
    public event Action<DatabaseItemViewModel>? ExportRequested;
    public event Action? ExportAllRequested;
    public event Action<DatabaseItemViewModel>? RemoveRequested;
    public event Action<DatabaseAnalysisDto>? NewRequested;

    /// <summary>The user leaves the panel with the keyboard.</summary>
    public event Action? Left;

    /// <summary>The keyboard is now outside the panel and its list of types.</summary>
    public event Action? KeyboardLost;

    public DatabasesPanel()
    {
        InitializeComponent();
        List.Opened += item => Opened?.Invoke(item);
        List.StructureRequested += item => StructureRequested?.Invoke(item);
        List.EditRequested += item => EditRequested?.Invoke(item);
        List.ExportRequested += item => ExportRequested?.Invoke(item);
        List.RemoveRequested += item => RemoveRequested?.Invoke(item);
        _typesTimer.Tick += (_, _) => FollowMouse();
        // The panel keeps its width while it is open. Otherwise it would move at each letter of a search.
        SizeChanged += (_, change) => MinWidth = Math.Max(MinWidth, change.NewSize.Width);
        IsVisibleChanged += (_, _) => CloseTypes();
        IsKeyboardFocusWithinChanged += (_, _) => FollowKeyboard();
        TypesBorder.IsKeyboardFocusWithinChanged += (_, _) => FollowKeyboard();
    }

    private static double SmallestWidth { get; set; } = 320;

    /// <summary>Forgets the previous search and list, and waits for the keyboard.</summary>
    /// <param name="availableWidth">Place in the window. The panel is as wide as its longest line, but never wider than this.</param>
    public void Clear(double availableWidth)
    {
        MinWidth = SmallestWidth;
        MaxWidth = Math.Max(SmallestWidth, availableWidth);
        _items = [];
        _error = null;
        _isLoaded = false;
        SearchBox.Text = "";
        ShowMatchingItems();
        SearchBox.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    /// <param name="items">The saved databases.</param>
    /// <param name="openedId">Identifier of the database open at this moment, or null.</param>
    /// <param name="error">Why the databases cannot be shown, or null.</param>
    public void Show(IList<DatabaseItemViewModel> items, int? openedId, string? error)
    {
        foreach (var item in items)
            item.IsOpen = item.Database.Id == openedId;

        // An alphabetical list is easier to scan. The most recent databases are on the home page.
        _items = DatabaseItemViewModel.Merge(_items, items).OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        _error = error;
        _isLoaded = true;
        ShowMatchingItems();
    }

    /// <summary>Shows which databases are being analyzed.</summary>
    public void ShowAnalyses(AnalysisService analysis)
    {
        foreach (var item in _items)
            item.TakeAnalysis(analysis);
    }

    private void ShowMatchingItems()
    {
        ExportAllButton.Visibility = _error is null && _items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        var search = SearchBox.Text.Trim();
        List.Items = _items.Where(item => item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)).ToList();
        Message.Text = _error
            ?? (!_isLoaded ? "Loading databases..."
                : _items.Count == 0 ? "No databases yet."
                : List.Items.Count == 0 ? "No databases match your search." : "");
    }

    // The list of types is another window, so its keyboard focus is not inside the panel for WPF.
    // Between the two, the focus is nowhere for a moment.
    private void FollowKeyboard() => Dispatcher.BeginInvoke(() =>
    {
        if (!IsKeyboardFocusWithin && !TypesBorder.IsKeyboardFocusWithin && !List.IsActionsMenuOpen)
            KeyboardLost?.Invoke();
    });

    private void ExportAll_Click(object sender, RoutedEventArgs e) => ExportAllRequested?.Invoke();

    #region Types of a new connection

    /// <summary>The types that the user can choose for a new connection.</summary>
    public IList<DatabaseAnalysisDto> Types
    {
        get => (IList<DatabaseAnalysisDto>)TypeList.ItemsSource ?? [];
        set
        {
            TypeList.ItemsSource = value;
            NoTypeText.Visibility = value.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    // After a click, the list waits for a choice. Opened by the mouse only, it closes when the mouse leaves.
    private void New_Click(object sender, RoutedEventArgs e)
    {
        if (TypesPopup.IsOpen && _keepsTypes)
            CloseTypes();
        else
            OpenTypes(InputManager.Current.MostRecentInputDevice is KeyboardDevice);
    }

    private void OpenTypes(bool withKeyboard)
    {
        _keepsTypes = true;
        TypesPopup.IsOpen = true;
        if (!withKeyboard)
            return;

        // The buttons exist only after the first layout. Without them, the focus would leave the panel.
        TypesBorder.UpdateLayout();
        TypesBorder.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    private void CloseTypes()
    {
        _typesTimer.Stop();
        _keepsTypes = false;
        if (TypesBorder.IsKeyboardFocusWithin)
            NewButton.Focus();
        TypesPopup.IsOpen = false;
    }

    // The delay lets the mouse cross the space between the button and the list.
    private void Types_MouseMoved(object sender, MouseEventArgs e)
    {
        _typesTimer.Stop();
        _typesTimer.Start();
    }

    private void FollowMouse()
    {
        _typesTimer.Stop();
        if (NewButton.IsMouseOver)
            TypesPopup.IsOpen = true;
        else if (!TypesBorder.IsMouseOver && !_keepsTypes)
            CloseTypes();
    }

    private void Type_Click(object sender, RoutedEventArgs e) =>
        NewRequested?.Invoke((DatabaseAnalysisDto)((FrameworkElement)sender).DataContext);

    #endregion

    private void Panel_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (TypesPopup.IsOpen && (e.Key == Key.Escape || (e.Key == Key.Left && TypesBorder.IsKeyboardFocusWithin)))
            CloseTypes();
        else if (e.Key == Key.Right && NewButton.IsKeyboardFocused)
            OpenTypes(true);
        else if (e.Key == Key.Escape)
            Left?.Invoke();
        else if (e.Key == Key.Down && SearchBox.IsKeyboardFocusWithin)
            List.FocusFirst();
        else if (e.Key == Key.Enter && SearchBox.IsKeyboardFocusWithin && List.Items.FirstOrDefault() is { } item)
            Opened?.Invoke(item);
        else
            return;

        e.Handled = true;
    }
}
