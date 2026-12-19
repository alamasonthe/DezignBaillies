using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions.Type;

namespace DezignBaillies.Views.PageHost;

public partial class WelcomePage : UserControl
{
    public IModuleCatalog Catalog { get; set; } = null!;

    public WelcomePage()
    {
        InitializeComponent();
    }

    private void NewConnection_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu
        {
            Style = (Style)FindResource("App.FlatMenu"),
            PlacementTarget = (Button)sender,
            Placement = PlacementMode.Bottom
        };

        foreach (var entry in Catalog.Filter<IConnectionPage>())
        {
            var item = new MenuItem { Header = entry.Contribution.Label, ToolTip = entry.Module.Name };
            item.Click += (_, _) => ShowConnectionPage(entry);
            menu.Items.Add(item);
        }

        if (menu.Items.Count == 0)
            menu.Items.Add(new MenuItem { Header = "No connection pages available", IsEnabled = false });

        menu.IsOpen = true;
    }

    private void ShowConnectionPage(ICatalogEntry entry)
    {
        MessageBox.Show(Window.GetWindow(this), $"{entry.Contribution.Label} ({entry.Module.Name})",
            "New connection", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
