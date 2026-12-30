using System.Windows.Controls;
using DezignBaillies.ViewModels.Databases;

namespace DezignBaillies.Views.PageHost;

/// <summary>Chooses the display settings of a database, below the connection page of its module.</summary>
public partial class DisplaySettingsPanel : UserControl
{
    public DisplaySettingsPanel(DisplaySettingsViewModel settings)
    {
        InitializeComponent();
        DataContext = settings;
    }
}
