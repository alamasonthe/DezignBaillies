using DesignSystem.Themes;

namespace DezignBaillies.Theming.Services
{
    public static class ThemeService
    {
        public static event Action<string>? ThemeChanged;

        public static string? CurrentTheme { get; set; }

        public static void ApplyTheme(string themeTag)
        {
            var theme = ThemeCatalog.Resolve(themeTag);
            System.Windows.Application.Current.Resources.MergedDictionaries[0] = new ThemeResources(theme);
            CurrentTheme = theme.Name;
            ThemeChanged?.Invoke(theme.Name);
        }
    }
}