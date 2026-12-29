using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DezignBaillies.Adapters;

namespace DezignBaillies.Views.PageHost;

/// <summary>Shows all the saved databases, with a search. It is opened from the title bar.</summary>
public partial class DatabasesPanel : UserControl
{
    private IList<DatabaseItemAdapter> _items = [];
    private string? _error;
    private bool _isLoaded;

    public event Action<DatabaseItemAdapter>? Opened;
    public event Action<DatabaseItemAdapter>? EditRequested;
    public event Action<DatabaseItemAdapter>? RemoveRequested;
    public event Action? NewRequested;

    /// <summary>The user leaves the panel with the keyboard.</summary>
    public event Action? Left;

    public DatabasesPanel()
    {
        InitializeComponent();
        List.Opened += item => Opened?.Invoke(item);
        List.EditRequested += item => EditRequested?.Invoke(item);
        List.RemoveRequested += item => RemoveRequested?.Invoke(item);
    }

    /// <summary>Forgets the previous search and list, and waits for the keyboard.</summary>
    public void Clear()
    {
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
    public void Show(IList<DatabaseItemAdapter> items, int? openedId, string? error)
    {
        foreach (var item in items)
            item.IsOpen = item.Database.Id == openedId;

        // An alphabetical list is easier to scan. The most recent databases are on the home page.
        _items = items.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        _error = error;
        _isLoaded = true;
        ShowMatchingItems();
    }

    private void ShowMatchingItems()
    {
        var search = SearchBox.Text.Trim();
        List.Items = _items.Where(item => item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)).ToList();
        Message.Text = _error
            ?? (!_isLoaded ? "Loading databases..."
                : _items.Count == 0 ? "No databases yet."
                : List.Items.Count == 0 ? "No databases match your search." : "");
    }

    private void New_Click(object sender, RoutedEventArgs e) => NewRequested?.Invoke();

    private void Panel_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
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
