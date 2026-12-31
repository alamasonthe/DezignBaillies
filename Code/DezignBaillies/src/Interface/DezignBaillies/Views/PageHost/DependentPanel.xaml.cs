using System.Windows;
using System.Windows.Controls;
using DezignBaillies.ViewModels.Workspace;

namespace DezignBaillies.Views.PageHost;

/// <summary>Shows the views or the stored procedures of a database.</summary>
public partial class DependentPanel : UserControl
{
    /// <summary>The user wants to see the tables of an object.</summary>
    public event Action<DependentItemViewModel>? Opened;

    /// <summary>The user wants to add the tables of an object to the edited perspective, or to remove them.</summary>
    public event Action<DependentItemViewModel>? Toggled;

    /// <summary>The user wants to see the first rows of a view.</summary>
    public event Action<DependentItemViewModel>? DataRequested;

    public DependentPanel() => InitializeComponent();

    private void Item_Click(object sender, RoutedEventArgs e) => Opened?.Invoke(GetItem(sender));

    private void Add_Click(object sender, RoutedEventArgs e) => Toggled?.Invoke(GetItem(sender));

    private void Data_Click(object sender, RoutedEventArgs e) => DataRequested?.Invoke(GetItem(sender));

    private static DependentItemViewModel GetItem(object sender) => (DependentItemViewModel)((FrameworkElement)sender).DataContext;
}
