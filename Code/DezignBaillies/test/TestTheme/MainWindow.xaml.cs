using System.Windows;
using System.Windows.Controls;
using DesignSystem.Themes;
using DezignBaillies.Theming.Services;

namespace TestTheme;

public partial class MainWindow : Window
{
    private IList<Example> examples = [];
    public MainWindow()
    {
        InitializeComponent();
        foreach (var theme in ThemeCatalog.Themes)
        {
            var button = new Button { Content = theme.Label, Tag = theme, Margin = new Thickness(6,0,0,0) };
            button.Click += (_, _) => ChangeTheme(theme);
            ThemeButtons.Children.Add(button);
        }
        var current = ThemeCatalog.Themes.First();
        ChangeTheme(current);

        var styles = Application.Current.Resources.MergedDictionaries[1];
        foreach (var dictionary in styles.MergedDictionaries)
        {
            var file = dictionary.Source.OriginalString.Split('/').Last();
            foreach (var key in dictionary.Keys)
                examples.Add(new Example(file, key is Type type ? type.Name : key.ToString()!, dictionary[key]));
            AddTab(file);
        }
        AddTab("Styles.xaml");
        foreach (var role in current.Colors.Keys.Concat(current.ColorAliases.Keys))
            examples.Add(new Example("Palettes.cs", "App." + role, role));
        AddTab("Palettes.cs");
        Summary.Text = $"{Files.Items.Count} files   /   {examples.Count(x => x.Value is Style)} styles   /   {ThemeCatalog.Themes.Count} themes";
        Files.SelectedItem = Files.Items.Cast<TabItem>().First(tab => (string)tab.Tag == "Buttons.xaml");
    }

    private void AddTab(string file)
    {
        var label = file.Split('.')[0];
        var count = examples.Count(item => item.File == file && item.Value is Style);
        Files.Items.Add(new TabItem { Header = $"{label} ({count})", ToolTip = file, Tag = file });
    }

    private void ChangeTheme(Theme theme)
    {
        ThemeService.ApplyTheme(theme.Name);
        foreach (Button button in ThemeButtons.Children)
            button.Style = (Style)FindResource(button.Tag == theme ? "Button.PrimaryCommand" : "Button.Command");
    }

    private void ChangeFile(object sender, SelectionChangedEventArgs e)
    {
        if (e.OriginalSource != Files || Files.SelectedItem is not TabItem tab || tab.Content != null)
            return;

        var file = (string)tab.Tag;
        var page = new DockPanel { Margin = new Thickness(24, 18, 8, 0) };
        var title = new TextBlock { Text = file, Style = (Style)FindResource("Text.DialogTitle"), Margin = new Thickness(0,0,0,14) };
        DockPanel.SetDock(title, Dock.Top);
        page.Children.Add(title);
        var list = new StackPanel();
        Grid.SetIsSharedSizeScope(list, true);
        var scroll = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };

        // Styles.xaml only merges the dictionaries. Its tab links to the source files.
        if (file == "Styles.xaml")
        {
            foreach (TabItem source in Files.Items)
            {
                var sourceFile = (string)source.Tag;
                if (sourceFile is "Styles.xaml" or "Palettes.cs") continue;
                var link = new Button { Style = (Style)FindResource("Button.Command"),
                    Content = sourceFile, Margin = new Thickness(0,0,14,12) };
                link.Click += (_, _) => Files.SelectedItem = source;
                list.Children.Add(link);
            }
        }
        else
        {
            var entries = examples.Where(item => item.File == file).OrderBy(item => item.Name);
            foreach (var group in entries.GroupBy(item => item.Kind).OrderBy(group => group.Key))
                list.Children.Add(new PreviewCard(group.ToList()));
        }

        page.Children.Add(scroll);
        tab.Content = page;
    }
}
