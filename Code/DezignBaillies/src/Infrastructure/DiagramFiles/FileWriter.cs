using System.Text;

namespace DiagramFiles;

internal static class FileWriter
{
    internal static async Task WriteAsync(string path, string text, Encoding encoding)
    {
        // The existing file is replaced only once the new one is complete.
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllTextAsync(temporaryPath, text, encoding);
            File.Move(temporaryPath, path, true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }
}
