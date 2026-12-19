using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Windows.Media;
using DesignSystem.Icons;
using DesignSystem.Themes;
using DezignBaillies.Theming.Services;
using DezignBaillies.Adapters;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Views;
using DezignBaillies.Views.DialogHost;
using DezignBaillies.Views.DialogHost.Pages.Settings;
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
    public void AppLoadsThemesAndFluentIcons()
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = new DezignBaillies.App();
                try
                {
                    app.InitializeComponent();
                    var settings = new SettingsAdapter(new SettingsAdapterTests.SettingsStub());
                    var main = new MainWindow(settings, new ModuleCatalog());
                    Assert.NotNull(main.Icon);
                    var dialog = new ModalDialog("Settings", new SettingsPage(settings));
                    Assert.Equal("Settings", dialog.Title);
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
                        Style = (System.Windows.Style)app.FindResource("App.IconButton"),
                        Content = "ic_fluent_star_20_filled"
                    };
                    button.Measure(new System.Windows.Size(30, 30));
                    button.Arrange(new System.Windows.Rect(0, 0, 30, 30));
                    var image = new System.Windows.Media.Imaging.RenderTargetBitmap(30, 30, 96, 96, PixelFormats.Pbgra32);
                    image.Render(button);
                    var pixels = new byte[30 * 30 * 4];
                    image.CopyPixels(pixels, 120, 0);
                    Assert.Contains(pixels, value => value != 0);

                    foreach (var style in new[] { "App.IconButton", "App.FluentButtonClose" })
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
                }
                finally
                {
                    app.Shutdown();
                }
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
