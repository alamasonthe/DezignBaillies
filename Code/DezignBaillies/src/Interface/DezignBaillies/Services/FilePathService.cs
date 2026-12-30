using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using DezignBaillies.Contracts.Databases;
using Microsoft.Win32;

namespace DezignBaillies.Services;

/// <summary>Lets the user choose the files that the application writes, and the one of its own database.</summary>
public static class FilePathService
{
    #region Written files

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

    #endregion

    #region Diagram

    /// <returns>The file chosen by the user, or null.</returns>
    public static string? BrowseDiagram(Window owner, string diagramName, IDatabaseDiagram diagram) =>
        Browse(owner, "Save diagram", $"{diagram.Format} diagram", diagramName, diagram.FileExtension);

    public static string GetDiagramFilter(IDatabaseDiagram diagram) => GetFilter($"{diagram.Format} diagram", diagram.FileExtension);

    #endregion

    #region Database of the application

    /// <returns>The file chosen by the user, or null.</returns>
    public static string? BrowseDatabase(Window owner, string value)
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

    public static bool IsValidDatabase(string value)
    {
        var path = Environment.ExpandEnvironmentVariables(value);
        var fileName = Path.GetFileName(path);
        return Path.IsPathFullyQualified(path) && fileName.Length > 0 &&
               fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
               !Directory.Exists(path) && Directory.Exists(Path.GetDirectoryName(path));
    }

    #endregion
}
