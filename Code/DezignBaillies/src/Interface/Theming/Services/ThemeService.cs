using System.Windows;

namespace Theming.Services
{
    public static class ThemeService
    {
        public static event Action<string>? ThemeChanged;

        public static string? CurrentTheme { get; set; }

        public static void ApplyTheme(string themeTag)
        {
            System.Windows.Application.Current.Resources.MergedDictionaries[0] = new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Theming;component/Themes/{themeTag}.xaml", UriKind.Absolute)
            };

            CurrentTheme = themeTag;
            ThemeChanged?.Invoke(themeTag);
        }
    }
}