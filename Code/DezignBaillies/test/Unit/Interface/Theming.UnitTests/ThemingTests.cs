using System.Runtime.ExceptionServices;
using System.Windows.Media;
using Theming.Services;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ThemingTests
{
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
                    Assert.Equal(3, app.Resources.MergedDictionaries.Count);
                    var colors = new HashSet<Color>();
                    foreach (string theme in new[] { "Light", "HighContrast", "Dark" })
                    {
                        ThemeService.ApplyTheme(theme);
                        Assert.Equal(theme, ThemeService.CurrentTheme);
                        var brush = Assert.IsType<SolidColorBrush>(app.FindResource("App.Background"));
                        Assert.True(colors.Add(brush.Color));
                    }
                    Assert.NotEmpty(IconService.FluentGlyph("ic_fluent_weather_sunny_24_regular"));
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
