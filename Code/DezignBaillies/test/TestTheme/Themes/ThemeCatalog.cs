using DesignSystem.Colors;

namespace DesignSystem.Themes;

public static class ThemeCatalog
{
    public static IList<Theme> Themes { get; set; } =
    [
        new Theme
        {
            Name = "Light", Label = "Light", Colors = Palettes.Light,
            IconName = "ic_fluent_weather_sunny_24_regular"
        },
        new Theme
        {
            Name = "Dark", Label = "Dark", Colors = Palettes.Dark,
            IconName = "ic_fluent_weather_moon_24_regular"
        },
        new Theme
        {
            Name = "HighContrast", Label = "High contrast", Colors = Palettes.HighContrast,
            IconName = "ic_fluent_heart_circle_24_regular"
        }
    ];

    public static string DefaultName { get; set; } = "Dark";

    public static Theme Resolve(string? name) =>
        Themes.FirstOrDefault(theme => theme.Name == name)
        ?? Themes.Single(theme => theme.Name == DefaultName);

    public static Theme Next(string? name)
    {
        var current = Resolve(name);
        return Themes[(Themes.IndexOf(current) + 1) % Themes.Count];
    }
}
