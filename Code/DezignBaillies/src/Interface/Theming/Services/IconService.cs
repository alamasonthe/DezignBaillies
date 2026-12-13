using System.IO;
using System.Text.Json;
using System.Windows.Resources;
using System.Windows;

namespace Theming.Services
{
    public static class IconService
    {
        private static Dictionary<string, int> FluentIconMap = LoadFluentIconMap();

        public static Dictionary<string, int> LoadFluentIconMap()
        {
            Uri uri = new(
                "pack://application:,,,/Theming;component/Fonts/FluentSystemIcons-Regular.json",
                UriKind.Absolute);
            StreamResourceInfo? resourceInfo = System.Windows.Application.GetResourceStream(uri);

            if (resourceInfo == null)
            {
                throw new FileNotFoundException("FluentSystemIcons-Regular.json introuvable. Vérifie le chemin et Build Action = Resource.");
            }

            using Stream stream = resourceInfo.Stream;

            return JsonSerializer.Deserialize<Dictionary<string, int>>(stream)
                ?? throw new InvalidOperationException("Le mapping Fluent Icons est vide ou invalide.");
        }

        public static string? FindFluentGlyph(string? iconName)
        {
            return iconName is not null && FluentIconMap.TryGetValue(iconName, out int codePoint)
                ? char.ConvertFromUtf32(codePoint)
                : null;
        }

        public static string FluentGlyph(string iconName)
        {
            return FindFluentGlyph(iconName)
                ?? throw new KeyNotFoundException($"Unknown Fluent icon '{iconName}'.");
        }
    }
}
