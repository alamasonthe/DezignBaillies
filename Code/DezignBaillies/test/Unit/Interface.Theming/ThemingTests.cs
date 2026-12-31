using System.Text.Json;
using System.Windows.Media;
using DesignSystem.Icons;
using DesignSystem.Themes;
using DezignBaillies.Theming.Services;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ThemingTests
{
    [Theory]
    [InlineData("Regular")]
    [InlineData("Filled")]
    public void EmbeddedIconsProduceVectorPaths(string variant)
    {
        using var stream = typeof(IconService).Assembly.GetManifestResourceStream(
            $"DesignSystem.Icons.FluentSystemIcons-{variant}.json");
        Assert.NotNull(stream);
        var names = JsonSerializer.Deserialize<Dictionary<string, int>>(stream);
        Assert.NotNull(names);
        Assert.NotEmpty(names);
        IIconService icons = new IconService();
        foreach (var name in names.Keys)
        {
            var icon = icons.GetIcon(name);
            Assert.True(icon.Width > 0 && icon.Height > 0);
            Assert.False(Geometry.Parse(icon.PathData).IsEmpty(), name);
        }
    }

    [Fact]
    public void AppLoadsThemesAndFluentIcons() => WpfApplication.Run(app =>
    {
        Assert.Equal(2, app.Resources.MergedDictionaries.Count);
        var icons = new IconService();
        var colors = new HashSet<Color>();
        foreach (string theme in new[] { "Light", "HighContrast", "Dark" })
        {
            ThemeService.ApplyTheme(theme);
            Assert.Equal(theme, ThemeService.CurrentTheme);
            var definition = ThemeCatalog.Resolve(theme);
            var icon = icons.GetIcon(definition.IconName);
            Assert.False(Geometry.Parse(icon.PathData).IsEmpty());
            foreach (var (role, hex) in definition.Colors)
            {
                var expected = (Color)ColorConverter.ConvertFromString(hex);
                Assert.Equal(expected, app.FindResource($"App.Color.{role}"));
                Assert.Equal(expected, Assert.IsType<SolidColorBrush>(app.FindResource($"App.{role}")).Color);
            }
            var brush = Assert.IsType<SolidColorBrush>(app.FindResource("App.Background"));
            Assert.True(colors.Add(brush.Color));
        }
        var button = new System.Windows.Controls.Button
        {
            Style = (System.Windows.Style)app.FindResource("Button.Icon"),
            Content = "ic_fluent_star_20_filled"
        };
        button.Measure(new System.Windows.Size(30, 30));
        button.Arrange(new System.Windows.Rect(0, 0, 30, 30));
        var image = new System.Windows.Media.Imaging.RenderTargetBitmap(30, 30, 96, 96, PixelFormats.Pbgra32);
        image.Render(button);
        var pixels = new byte[30 * 30 * 4];
        image.CopyPixels(pixels, 120, 0);
        Assert.Contains(pixels, value => value != 0);

        foreach (var style in new[] { "Button.Icon", "Button.CloseWindow" })
        {
            button.Style = (System.Windows.Style)app.FindResource(style);
            button.Measure(new System.Windows.Size(30, 30));
            button.Arrange(new System.Windows.Rect(0, 0, 30, 30));
            image.Render(button);
            foreach (var point in new[] { new System.Windows.Point(15, 15), new System.Windows.Point(2, 2) })
            {
                // The off-screen button has no input source. Skip non-interactive icon visuals.
                System.Windows.DependencyObject? target = null;
                VisualTreeHelper.HitTest(button,
                    visual => visual is System.Windows.UIElement { IsHitTestVisible: false }
                        ? HitTestFilterBehavior.ContinueSkipSelfAndChildren
                        : HitTestFilterBehavior.Continue,
                    hit =>
                    {
                        target = hit.VisualHit;
                        return HitTestResultBehavior.Stop;
                    },
                    new PointHitTestParameters(point));
                Assert.IsType<System.Windows.Controls.Border>(target);
            }
        }

        CheckStyles(app);
    });

    // A resource missing in a template is only found when the template is used.
    private static void CheckStyles(System.Windows.Application app)
    {
        var styles = GetStyles(app.Resources).DistinctBy(style => style.Key).ToList();
        Assert.True(styles.Count > 40);
        foreach (var (key, style) in styles)
        {
            if (style.TargetType.IsAbstract || !typeof(System.Windows.FrameworkElement).IsAssignableFrom(style.TargetType)
                || style.TargetType == typeof(System.Windows.Window) || style.TargetType == typeof(System.Windows.Controls.ContextMenu))
                continue;

            var element = (System.Windows.FrameworkElement)Activator.CreateInstance(style.TargetType)!;
            element.Style = style;
            var failure = Record.Exception(() =>
            {
                element.ApplyTemplate();
                element.Measure(new System.Windows.Size(300, 300));
            });
            Assert.True(failure is null, $"{key}: {failure}");
        }
    }

    private static IEnumerable<KeyValuePair<string, System.Windows.Style>> GetStyles(System.Windows.ResourceDictionary resources) =>
        resources.Keys.OfType<string>().Where(key => resources[key] is System.Windows.Style)
            .Select(key => KeyValuePair.Create(key, (System.Windows.Style)resources[key]))
            .Concat(resources.MergedDictionaries.SelectMany(GetStyles));
}
