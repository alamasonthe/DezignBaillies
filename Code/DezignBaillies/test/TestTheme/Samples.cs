using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using DezignBaillies.Theming;
using ICSharpCode.AvalonEdit;

namespace TestTheme;

public static class Samples
{
    private static Style Find(string key) => (Style)Application.Current.FindResource(key);

    private static object Data(string key) => new
    {
        Name = "Orders", Description = "Order details", IsAvailable = true, IsShown = true, IsOpen = true,
        IsAnalyzing = false, IsSelected = true, IsEditing = key == "Perspectives.VisibleDuringEdition",
        IsExpanded = false, IsEnlarged = false, CanChoose = true, HasTables = true, IsAdded = false,
        IsKey = true, CanAdd = key == "Perspectives.AddButton", UserCount = 3, UsersText = "3 users",
        IsAlertShown = false, HasErrors = false, IsDifferent = true, State = "Different", HasParts = true,
        Count = 2, CountText = " (2)", Level = 1, ObjectType = "Table", Result = "Modified",
        ToggleText = "Show panel", EnlargeText = "Expand", ResizeText = "Resize", ExpanderName = "Details",
        IconName = "ic_fluent_checkmark_20_regular", Tables = Array.Empty<string>(), Item = "Orders",
        List = new { HasResult = false }, Details = new { Lines = new[] { "Orders" } },
        Sheet = new { Name = "Orders" }, Panels = new { Sql = new { IsEnlarged = false } },
        Documentation = new { IsOverviewShown = true },
        Selection = new { IsEntireDatabase = true, Tables = new { TableUsers = (object?)null } },
        Choices = new { CanChoose = true }, Target = new { Name = "Orders" }, Explanation = "Customer orders"
    };

    public static FrameworkElement Measure(string name, object value)
    {
        if (value is string role)
        {
            var swatch = new Border { Height = 36, CornerRadius = new CornerRadius(4) };
            swatch.SetResourceReference(Border.BackgroundProperty, name);
            var label = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0,6,0,0) };
            label.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Background.Color") { Source = swatch });
            return new StackPanel { Children = { swatch, label } };
        }
        var text = new TextBlock { Text = value.ToString(), HorizontalAlignment = HorizontalAlignment.Center };
        if (value is FontFamily font) text.FontFamily = font;
        if (value is double size && name.StartsWith("FontSize.")) text.FontSize = size;
        var sample = new Border { Child = text, Padding = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Center };
        sample.SetResourceReference(Border.BackgroundProperty, "App.Selection");
        if (value is Thickness spacing) sample.Padding = spacing;
        if (value is CornerRadius corners) sample.CornerRadius = corners;
        if (value is double number)
        {
            if (name.StartsWith("Height.")) sample.Height = number;
            if (name.StartsWith("Opacity.")) sample.Opacity = number;
            if (name.StartsWith("Corner.")) sample.CornerRadius = new CornerRadius(number);
            if (name.StartsWith("Width.")) sample.Width = number;
        }
        return sample;
    }

    public static FrameworkElement Create(string key, Style style)
    {
        var data = Data(key);
        var target = style.TargetType;
        if (key == "Focus.Outline")
            return new Grid { Children = { new Button { Content = "Keyboard focus", Style = Find("Button.Command") },
                new Control { Style = style, IsHitTestVisible = false } } };
        if (target == typeof(Window))
        {
            var show = new Button { Content = "Open sample window", Style = Find("Button.Command") };
            show.Click += (_, _) =>
            {
                var close = new Button { Content = "Close", Style = Find("Button.Command"), HorizontalAlignment = HorizontalAlignment.Center };
                var window = new Window { Title = "Sample", Owner = Window.GetWindow(show), Style = style,
                    Width = 400, Height = 180, Content = close, WindowStartupLocation = WindowStartupLocation.CenterOwner };
                close.Click += (_, _) => window.Close();
                window.ShowDialog();
            };
            return show;
        }
        if (target == typeof(Run))
            return new TextBlock(new Run("Table") { Style = style, DataContext = data });
        if (target == typeof(DataGrid) || target == typeof(DataGridColumnHeader) ||
            target == typeof(DataGridRow) || target == typeof(DataGridCell))
        {
            var table = new DataGrid { Style = Find("DataTable.Table"), IsReadOnly = true, MaxHeight = 148,
                ItemsSource = new[] { new { Table = "Orders", Columns = 8 }, new { Table = "Customers", Columns = 4 } } };
            if (target == typeof(DataGrid)) table.Style = style;
            if (target == typeof(DataGridColumnHeader)) table.ColumnHeaderStyle = style;
            if (target == typeof(DataGridRow)) table.RowStyle = style;
            if (target == typeof(DataGridCell)) table.CellStyle = style;
            return table;
        }
        if (target == typeof(FrameworkElement))
            return new Border { Style = style, DataContext = data, Child = new TextBlock { Text = "Orders" } };
        if (target == typeof(ContextMenu) || target == typeof(MenuItem))
        {
            var button = new Button { Content = "Open menu", Style = Find("Button.Command") };
            var menu = new ContextMenu { Style = target == typeof(ContextMenu) ? style : Find("Menu.Frame") };
            if (target == typeof(MenuItem)) menu.ItemContainerStyle = style;
            foreach (var name in new[] { "Orders", "Customers" })
                menu.Items.Add(new MenuItem { Header = name, DataContext = new { Name = name, IsSelected = true, IsAvailable = true } });
            button.ContextMenu = menu;
            button.Click += (_, _) =>
            {
                menu.PlacementTarget = button;
                menu.Placement = PlacementMode.Bottom;
                menu.IsOpen = true;
            };
            return button;
        }
        if (target == typeof(TabControl) || target == typeof(TabItem))
        {
            var tabs = new TabControl { Style = target == typeof(TabControl) ? style : Find("DatabaseTools.Tabs") };
            if (target == typeof(TabItem)) tabs.ItemContainerStyle = style;
            foreach (var name in new[] { "Tables", "Views" })
                tabs.Items.Add(new TabItem { Header = name, Content = name == "Tables" ? "Orders" : "Sales" });
            return tabs;
        }
        if (target == typeof(ListBoxItem) || target == typeof(ListBox))
        {
            var list = new ListBox { Style = Find("ObjectList.SectionRows"), MaxHeight = 96, DataContext = data };
            if (target == typeof(ListBoxItem)) list.ItemContainerStyle = style;
            list.Items.Add(data);
            return list;
        }
        if (target == typeof(ComboBoxItem))
            return new ComboBox { Style = Find("Field.FramedChoice"), ItemContainerStyle = style,
                ItemsSource = new[] { "Orders", "Customers" }, SelectedIndex = 0, IsEditable = false };

        var element = (FrameworkElement)Activator.CreateInstance(target)!;
        element.DataContext = data;
        element.Style = style;
        Populate(key, element);
        if (key == "Comparison.ScriptChoice")
            return new ListBox { DataContext = data, Items = { element }, Style = Find("ObjectList.SectionRows") };
        if (key is "Diagram.FirstHiddenLabel" or "Diagram.LastHiddenLabel")
            return new DockPanel { Tag = key == "Diagram.FirstHiddenLabel" ? "AllLabels" : "SomeLabels", Children = { element } };
        return element;
    }

    private static void Populate(string key, FrameworkElement element)
    {
        switch (element)
        {
            case TextEditor editor:
                editor.Text = "SELECT Id, Name\nFROM Customers";
                editor.ShowLineNumbers = true;
                editor.Height = 64;
                break;
            case TextBox input:
                input.Text = "Orders";
                break;
            case TextBlock label:
                label.Text = key switch
                {
                    "Text.Error" => "The connection is unavailable.",
                    "ObjectList.SearchHint" => "Search tables",
                    "Perspectives.FirstTableHint" => "Add your first table",
                    _ => "Customer orders"
                };
                label.Tag = "";
                break;
            case FluentIcon icon:
                if (string.IsNullOrEmpty(icon.IconName)) icon.IconName = "ic_fluent_checkmark_20_regular";
                break;
            case GridSplitter splitter:
                splitter.Height = 54;
                break;
            case ScrollBar bar:
                bar.Height = 90;
                bar.ViewportSize = 0.5;
                break;
            case Thumb thumb:
                thumb.Width = 14;
                thumb.Height = 54;
                break;
            case ComboBox choice:
                choice.ItemsSource = new[] { new { Name = "Orders" }, new { Name = "Customers" } };
                choice.DisplayMemberPath = "Name";
                choice.SelectedIndex = 0;
                break;
            case ItemsControl items:
                items.Tag = new { HasRules = true, ColumnTitle = "Column" };
                items.ItemsSource = key switch
                {
                    "Documentation.Notices" => new[] { "Last analyzed today" },
                    "Documentation.LinkLists" => new[] { new { Key = "References", Value = new[] { Data(key) } } },
                    "ObjectList.Rows" => new[] { "Orders", "Customers" },
                    _ => new[] { new { Name = "CustomerId", DataType = "int", Rules = "FK", IsKey = true,
                        Key = "Table", Value = "Customers", Category = "Column", Explanation = "Foreign key" } }
                };
                break;
            case Expander expander:
                expander.Header = "Connection settings";
                expander.Content = "Server and credentials";
                expander.IsExpanded = true;
                break;
            case ScrollViewer viewer:
                viewer.Height = 84;
                viewer.Content = new TextBlock { Text = "Customers\nOrders\nProducts\nInvoices\nPayments\nSuppliers" };
                break;
            case Border border:
                if (key == "Window.DialogShade") border.Opacity = 1;
                if (key == "ObjectList.RowFocus") border.Visibility = Visibility.Visible;
                if (key is "Field.Frame" or "ObjectList.SearchField")
                    border.Child = new TextBox { Style = Find("Field.Text"), Text = "Find a table" };
                else if (key is not ("Comparison.ResultMark" or "Diagram.ToolbarSeparator" or "Comparison.TextSeparator" or "Window.DatabaseMark"))
                    border.Child = new TextBlock { Text = "Orders", VerticalAlignment = VerticalAlignment.Center };
                break;
            case Panel panel:
                panel.Children.Add(new TextBlock { Text = "Customer orders" });
                break;
            case ContentControl control:
                if (key == "ObjectList.SectionHeading") control.Tag = "3";
                if (key is "Perspectives.AddButton" or "ObjectList.UsersButton") break;
                if (control.Content == null)
                    control.Content = key switch
                    {
                        "Button.CloseWindow" => "ic_fluent_dismiss_16_regular",
                        "Button.Icon" or "DatabaseList.AnalyzeButton" or "Comparison.SwapButton" or "Diagram.Direction"
                            => "ic_fluent_arrow_sync_20_regular",
                        "Button.Command" or "Button.PrimaryCommand" or "Button.DiscreetCommand" or "Button.PanelCommand" => "Save",
                        "Button.WithoutBorder" => "OK",
                        "Comparison.AnalyzeButton" => "Analyze",
                        "Diagram.ShowSqlButton" => "SQL",
                        _ => "Orders"
                    };
                if (key == "ScrollBar.PageButton")
                {
                    control.Height = 35;
                    return;
                }
                if (key == "ScrollBar.LineButton") control.Tag = "M 0 0 L 4 4 L 8 0";
                break;
        }
    }
}
