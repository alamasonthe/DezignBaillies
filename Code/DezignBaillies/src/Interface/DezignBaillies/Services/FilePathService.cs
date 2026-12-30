using System.IO;
using System.Text.RegularExpressions;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Services;

/// <summary>Names and types of the files that the user chooses.</summary>
public static class FilePathService
{
    public static string GetFilter(string kind, string extension) => $"{kind} (*.{extension})|*.{extension}|All files (*.*)|*.*";

    public static string GetFileName(string name, string extension)
    {
        name = string.Join("_", name.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.');

        // Windows reserves the names of its devices.
        var isReserved = Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)?(\.|$)",
            RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        return $"{(isReserved ? "_" : "")}{name}.{extension}";
    }

    public static string GetDiagramFilter(IDatabaseDiagram diagram) => GetFilter($"{diagram.Format} diagram", diagram.FileExtension);

    public static bool IsValidDatabase(string value)
    {
        var path = Environment.ExpandEnvironmentVariables(value);
        var fileName = Path.GetFileName(path);
        return Path.IsPathFullyQualified(path) && fileName.Length > 0 &&
               fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
               !Directory.Exists(path) && Directory.Exists(Path.GetDirectoryName(path));
    }
}
