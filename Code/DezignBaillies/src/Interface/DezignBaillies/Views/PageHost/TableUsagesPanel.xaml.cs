using System.Windows;
using System.Windows.Controls;
using DezignBaillies.ViewModels.Workspace;

namespace DezignBaillies.Views.PageHost;

/// <summary>Shows the views, the stored procedures and the functions that use a table.</summary>
public partial class TableUsagesPanel : UserControl
{
    /// <summary>The user goes back to the tables.</summary>
    public event Action? Closed;

    /// <summary>The user wants to see the tables of an object.</summary>
    public event Action<DependentItemViewModel>? Opened;

    /// <summary>The user wants to add the tables of an object to the edited perspective, or to remove them.</summary>
    public event Action<DependentItemViewModel>? Toggled;

    public TableUsagesPanel() => InitializeComponent();

    /// <summary>The keyboard follows the user into this list.</summary>
    public void FocusBack() => BackButton.Focus();

    private void Back_Click(object sender, RoutedEventArgs e) => Closed?.Invoke();

    private void Item_Click(object sender, RoutedEventArgs e) => Opened?.Invoke(GetItem(sender));

    private void Add_Click(object sender, RoutedEventArgs e) => Toggled?.Invoke(GetItem(sender));

    private static DependentItemViewModel GetItem(object sender) => (DependentItemViewModel)((FrameworkElement)sender).DataContext;
}
