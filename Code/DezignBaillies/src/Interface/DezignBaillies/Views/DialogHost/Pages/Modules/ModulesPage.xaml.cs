using System.Windows;
using System.Windows.Controls;
using DezignBaillies.Adapters;

namespace DezignBaillies.Views.DialogHost.Pages.Modules;

public partial class ModulesPage : UserControl
{
    private ModulesAdapter _adapter;

    public ModulesPage(ModulesAdapter adapter)
    {
        _adapter = adapter;
        InitializeComponent();
        Loaded += LoadModules;
    }

    private async void LoadModules(object sender, RoutedEventArgs e)
    {
        Loaded -= LoadModules;
        try
        {
            var items = await Task.Run(_adapter.LoadAsync);
            ModuleList.ItemsSource = items;
            if (items.Count == 0)
            {
                Summary.Text = "No modules found.";
                return;
            }

            var loaded = items.Count(item => item.IsLoaded);
            Summary.Text = $"{loaded} of {items.Count} loaded";
            ModuleList.SelectedIndex = 0;
        }
        catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException)
        {
            Summary.Text = "The modules folder could not be read.";
        }
    }
}
