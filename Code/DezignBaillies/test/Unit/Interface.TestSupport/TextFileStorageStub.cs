using System.Text;
using DezignBaillies.Contracts.Persistence;

namespace TestSupport;

public class TextFileStorageStub : ITextFileStorage
{
    public (string Path, string Text, Encoding Encoding)? Saved { get; set; }
    public Exception? Error { get; set; }

    /// <summary>The files that already exist, then the written ones.</summary>
    public IDictionary<string, string> Files { get; set; } = new Dictionary<string, string>();

    public IList<string> Folders { get; set; } = [];

    public bool Exists(string path) => Files.ContainsKey(path);

    public void CreateFolder(string path) => Folders.Add(path);

    public Task SaveAsync(string path, string text, Encoding encoding)
    {
        Saved = (path, text, encoding);
        if (Error is not null)
            return Task.FromException(Error);

        Files[path] = text;
        return Task.CompletedTask;
    }
}
