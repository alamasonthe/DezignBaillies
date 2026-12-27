using System.Windows.Controls;
using DezignBaillies.Contracts.Catalog;

namespace DezignBaillies.Views.PageHost;

public partial class WelcomePage : UserControl
{
    public IFeatureCatalog Catalog { get; set; } = null!;

    public WelcomePage()
    {
        InitializeComponent();
    }
}
