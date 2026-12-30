using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using Microsoft.Win32;

namespace DezignBaillies.Adapters;

public static class FilePathAdapter
{
    /// <returns>The file chosen by the user, or null.</returns>
    public static string? Browse(Window owner, string title, string kind, string name, string extension)
    {
        var picker = new SaveFileDialog
        {
            Title = title,
            Filter = GetFilter(kind, extension),
            DefaultExt = extension,
            FileName = GetFileName(name, extension)
        };
        return picker.ShowDialog(owner) == true ? picker.FileName : null;
    }

    public static string GetFilter(string kind, string extension) => $"{kind} (*.{extension})|*.{extension}|All files (*.*)|*.*";

    public static string GetFileName(string name, string extension)
    {
        name = string.Join("_", name.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.');

        // Windows reserves the names of its devices.
        var isReserved = Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)?(\.|$)",
            RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        return $"{(isReserved ? "_" : "")}{name}.{extension}";
    }
}
