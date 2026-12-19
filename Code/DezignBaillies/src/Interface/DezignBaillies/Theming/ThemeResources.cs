using System.Windows;
using System.Windows.Media;
using DesignSystem.Themes;

namespace DezignBaillies.Theming;

public class ThemeResources : ResourceDictionary
{
    public ThemeResources() : this(ThemeCatalog.Resolve(null)) { }

    public ThemeResources(Theme theme)
    {
        foreach (var (role, hex) in theme.Colors)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var brush = new SolidColorBrush(color);
            if (role == "ModalOverlay")
                brush.Opacity = theme.ModalOverlayOpacity;

            this[$"App.Color.{role}"] = color;
            this[$"App.{role}"] = brush;
        }
        foreach (var (alias, role) in theme.ColorAliases)
            this[$"App.{alias}"] = this[$"App.{role}"];
    }
}
