using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Databases;

namespace DezignBaillies.Views.Controls;

/// <summary>Saved databases, with the actions on each one.</summary>
public partial class DatabaseList : UserControl
{
    public event Action<DatabaseItemViewModel>? Opened;
    public event Action<DatabaseItemViewModel>? StructureRequested;
    public event Action<DatabaseItemViewModel>? EditRequested;
    public event Action<DatabaseItemViewModel>? ExportRequested;
    public event Action<DatabaseItemViewModel>? RemoveRequested;

    public bool IsActionsMenuOpen { get; set; }

    public DatabaseList() => InitializeComponent();

    public IList<DatabaseItemViewModel> Items
    {
        get => (IList<DatabaseItemViewModel>?)Rows.ItemsSource ?? [];
        set
        {
            // New lines would lose the keyboard.
            if (!value.SequenceEqual(Items))
                Rows.ItemsSource = value;
        }
    }

    /// <summary>Shows which databases are being analyzed.</summary>
    public void ShowAnalyses(AnalysisService analysis)
    {
        foreach (var item in Items)
            item.TakeAnalysis(analysis);
    }

    /// <summary>Moves the keyboard to the first database, if there is one.</summary>
    public void FocusFirst() => Rows.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));

    private void Open_Click(object sender, RoutedEventArgs e) => Opened?.Invoke(GetItem(sender));

    private void GetStructure_Click(object sender, RoutedEventArgs e) => StructureRequested?.Invoke(GetItem(sender));

    private void Edit_Click(object sender, RoutedEventArgs e) => EditRequested?.Invoke(GetItem(sender));

    private void More_Click(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        var menu = button.ContextMenu;
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void Actions_Opened(object sender, RoutedEventArgs e)
    {
        var menu = (ContextMenu)sender;
        menu.DataContext = GetItem(menu.PlacementTarget);
        IsActionsMenuOpen = true;
    }

    private void Actions_Closed(object sender, RoutedEventArgs e)
    {
        IsActionsMenuOpen = false;
        var menu = (ContextMenu)sender;
        menu.ClearValue(ContextMenu.PlacementTargetProperty);
        menu.ClearValue(ContextMenu.PlacementProperty);
    }

    private void Export_Click(object sender, RoutedEventArgs e) => ExportRequested?.Invoke(GetItem(sender));

    private void Remove_Click(object sender, RoutedEventArgs e) => RemoveRequested?.Invoke(GetItem(sender));

    private static DatabaseItemViewModel GetItem(object sender) => (DatabaseItemViewModel)((FrameworkElement)sender).DataContext;
}
