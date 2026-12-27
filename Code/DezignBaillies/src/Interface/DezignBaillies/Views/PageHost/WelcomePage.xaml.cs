using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Views.PageHost;

public partial class WelcomePage : UserControl
{
    public IFeatureCatalog Catalog { get; set; } = null!;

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

        /*
        var pages = from module in Catalog.Modules
                    from page in module.Contributions
                    where page.Type == ContributionTypeEnum.ConnectionPage
                    select (page.Info.Label, module.Info.Name);

        foreach (var (label, moduleName) in pages)
        {
            var item = new MenuItem { Header = label, ToolTip = moduleName };
            item.Click += (_, _) => ShowConnectionPage(label, moduleName);
            menu.Items.Add(item);
        }

        if (menu.Items.Count == 0)
            menu.Items.Add(new MenuItem { Header = "No connection pages available", IsEnabled = false });

        menu.IsOpen = true;
        */
    }

    private void ShowConnectionPage(string label, string moduleName)
    {
        MessageBox.Show(Window.GetWindow(this), $"{label} ({moduleName})",
            "New connection", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
