using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using DezignBaillies.Contracts.Databases;
using Microsoft.Win32;

namespace DezignBaillies.Adapters;

public static class DiagramPathAdapter
{
    /// <returns>The file chosen by the user, or null.</returns>
    public static string? Browse(Window owner, string databaseName, IDatabaseDiagram diagram)
    {
        var picker = new SaveFileDialog
        {
            Title = "Save diagram",
            Filter = GetFilter(diagram),
            DefaultExt = diagram.FileExtension,
            FileName = GetFileName(databaseName, diagram)
        };
        return picker.ShowDialog(owner) == true ? picker.FileName : null;
    }

    public static string GetFilter(IDatabaseDiagram diagram) =>
        $"{diagram.Format} diagram (*.{diagram.FileExtension})|*.{diagram.FileExtension}|All files (*.*)|*.*";

    public static string GetFileName(string databaseName, IDatabaseDiagram diagram)
    {
        var name = string.Join("_", databaseName.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.');

        // Windows reserves the names of its devices.
        var isReserved = Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)?(\.|$)",
            RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        return $"{(isReserved ? "_" : "")}{name}.{diagram.FileExtension}";
    }
}
