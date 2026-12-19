using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace DezignBaillies.Adapters;

internal static class DatabasePathAdapter
{
    internal static string? Browse(Window owner, string value)
    {
        var path = Environment.ExpandEnvironmentVariables(value.Trim());
        var directory = Path.GetDirectoryName(path);
        var picker = new OpenFileDialog
        {
            Title = "Choose database location",
            Filter = "Database files (*.db)|*.db|All files (*.*)|*.*",
            DefaultExt = ".db",
            CheckFileExists = false,
            FileName = Path.GetFileName(path)
        };
        if (Directory.Exists(directory))
            picker.InitialDirectory = directory;

        return picker.ShowDialog(owner) == true ? picker.FileName : null;
    }

    internal static bool IsValid(string value)
    {
        var path = Environment.ExpandEnvironmentVariables(value);
        var fileName = Path.GetFileName(path);
        return Path.IsPathFullyQualified(path) && fileName.Length > 0 &&
               fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
               !Directory.Exists(path) && Directory.Exists(Path.GetDirectoryName(path));
    }
}
