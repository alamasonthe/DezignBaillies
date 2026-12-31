using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DezignBaillies.ViewModels.Workspace;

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
            var path = $"[{index}]";
            RowList.Columns.Add(new DataGridTextColumn
            {
                // As a plain text, an underscore of the name would become a keyboard shortcut.
                Header = new TextBlock { Text = name },
                Binding = new Binding(path) { Mode = BindingMode.OneTime, TargetNullValue = "NULL" },
                ElementStyle = CreateCellStyle(path)
            });
        }
    }

    // One line for each row. The tooltip shows the other lines of a value.
    private Style CreateCellStyle(string path)
    {
        var style = new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(MaxWidthProperty, 400d));
        style.Setters.Add(new Setter(MaxHeightProperty, 18d));
        style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
        style.Setters.Add(new Setter(ToolTipProperty, new Binding(path) { Mode = BindingMode.OneTime }));

        // A text "NULL" of the database keeps the normal look.
        var isNull = new DataTrigger { Binding = new Binding(path) { Mode = BindingMode.OneTime }, Value = null };
        isNull.Setters.Add(new Setter(TextBlock.FontStyleProperty, FontStyles.Italic));
        isNull.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("App.TextMuted")));
        style.Triggers.Add(isNull);
        return style;
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await ((FirstRowsViewModel)DataContext).RefreshAsync();

    private void Cancel_Click(object sender, RoutedEventArgs e) => ((FirstRowsViewModel)DataContext).Cancel();
}
