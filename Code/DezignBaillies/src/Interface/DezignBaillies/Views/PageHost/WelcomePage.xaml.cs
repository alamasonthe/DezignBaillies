using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DezignBaillies.Adapters;
using DezignBaillies.Views.DialogHost;

namespace DezignBaillies.Views.PageHost;

public partial class WelcomePage : UserControl
{
    public ConnectionsAdapter Connections { get; set; } = null!;

    public WelcomePage()
    {
        InitializeComponent();
    }

    public ContextMenu CreateConnectionMenu()
    {
        var menu = new ContextMenu { Style = (Style)FindResource("App.FlatMenu") };
        foreach (var item in Connections.GetDatabaseAnalyses())
        {
            var menuItem = new MenuItem { Header = item.Label, ToolTip = item.ModuleName };
            menuItem.Click += (_, _) => OpenConnectionPage(item);
            menu.Items.Add(menuItem);
        }

        if (menu.Items.Count == 0)
            menu.Items.Add(new MenuItem { Header = "No database modules available", IsEnabled = false });

        return menu;
    }

    private void NewConnection_Click(object sender, RoutedEventArgs e)
    {
        var menu = CreateConnectionMenu();
        menu.PlacementTarget = (Button)sender;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void OpenConnectionPage(DatabaseAnalysisItemAdapter item)
    {
        var owner = Window.GetWindow(this);
        ModalDialog dialog;
        try
        {
            dialog = CreateConnectionDialog(item);
        }
        catch (Exception error)
        {
            // The page comes from a module, so any exception is possible.
            DialogService.ShowMessage(owner, "New connection",
                $"The connection page of '{item.Label}' could not be opened: {error.Message}",
                "ic_fluent_error_circle_24_regular", "App.Danger");
            return;
        }

        dialog.Owner = owner;
        dialog.ShowDialog();
    }

    private ModalDialog CreateConnectionDialog(DatabaseAnalysisItemAdapter item)
    {
        var page = Connections.CreateConnectionPage(item.ContributionId) as FrameworkElement
            ?? throw new InvalidOperationException("The module does not provide a connection page.");

        return new ModalDialog($"New connection - {item.Label}", page, "ic_fluent_database_24_regular")
        {
            Width = 560,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize
        };
    }
}
