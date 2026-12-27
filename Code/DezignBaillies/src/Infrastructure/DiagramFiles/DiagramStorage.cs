using System.Text.RegularExpressions;
using DezignBaillies.Contracts.Persistence;

namespace DiagramFiles;

/// <summary>Temporary: writes the diagrams in files until the application can show them.</summary>
public class DiagramStorage(string folder) : IDiagramStorage
{
    public async Task<string> SaveAsync(string name, string format, string diagram)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"{GetSafeName(name)}.{GetSafeName(format)}");
        await File.WriteAllTextAsync(path, diagram);
        return path;
    }

    private static string GetSafeName(string name)
    {
        var safeName = string.Join("_", name.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.');

        // Windows reserves the names of its devices.
        var isReserved = Regex.IsMatch(safeName, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)?(\.|$)",
            RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        return isReserved ? $"_{safeName}" : safeName;
    }
}
