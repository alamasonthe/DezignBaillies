using System.Text;
using DezignBaillies.Contracts.Persistence;

namespace TextFiles;

public class TextFileStorage : ITextFileStorage
{
    public bool Exists(string path) => File.Exists(path);

    public void CreateFolder(string path) => Directory.CreateDirectory(path);

    public async Task SaveAsync(string path, string text, Encoding encoding)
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
