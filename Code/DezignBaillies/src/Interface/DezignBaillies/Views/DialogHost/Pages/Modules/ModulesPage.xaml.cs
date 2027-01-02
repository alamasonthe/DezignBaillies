using System.Windows.Controls;
using DezignBaillies.Adapters;
using DezignBaillies.Dtos;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Views.DialogHost.Pages.Modules;

public partial class ModulesPage : UserControl
{
    public ModulesPage(ModulesAdapter adapter)
    {
        InitializeComponent();
        ShowModules(adapter.GetModules());
    }

    private void ShowModules(IList<ModuleDto> modules)
    {
        ModuleList.ItemsSource = modules;
        if (modules.Count == 0)
        {
            Summary.Text = "No modules found.";
            return;
        }

        var loadedCount = modules.Count(item => item.Status == ModuleLoadStatusEnum.Loaded);
        Summary.Text = $"{loadedCount} of {modules.Count} loaded";
        ModuleList.SelectedIndex = 0;
    }
}
