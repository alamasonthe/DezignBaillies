using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DezignBaillies.ViewModels.Workspace;
using DezignBaillies.Views.Controls;

namespace DezignBaillies.Views.PageHost;

/// <summary>Shows the first rows of a table or of a view.</summary>
public partial class FirstRowsPanel : UserControl
{
    public static DependencyProperty ColumnNamesProperty { get; set; } = DependencyProperty.Register(nameof(ColumnNames), typeof(IList<string>),
        typeof(FirstRowsPanel), new PropertyMetadata(null, (sender, e) => ((FirstRowsPanel)sender).ShowColumns((IList<string>?)e.NewValue)));

    public FirstRowsPanel()
    {
        InitializeComponent();
        SetBinding(ColumnNamesProperty, new Binding(nameof(FirstRowsViewModel.ColumnNames)) { Mode = BindingMode.OneWay });
    }

    /// <summary>Each query has its own columns.</summary>
    public IList<string>? ColumnNames
    {
        get => (IList<string>?)GetValue(ColumnNamesProperty);
        set => SetValue(ColumnNamesProperty, value);
    }

    private void ShowColumns(IList<string>? names)
    {
        RowList.Columns.Clear();
        foreach (var (index, name) in (names ?? []).Index())
        {
            RowList.Columns.Add(new ValueColumn
            {
                // As a plain text, an underscore of the name would become a keyboard shortcut.
                Header = new TextBlock { Text = name },
                Binding = new Binding($"[{index}]") { Mode = BindingMode.OneTime, TargetNullValue = "NULL" }
            });
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await ((FirstRowsViewModel)DataContext).RefreshAsync();

    private void Cancel_Click(object sender, RoutedEventArgs e) => ((FirstRowsViewModel)DataContext).Cancel();
}
