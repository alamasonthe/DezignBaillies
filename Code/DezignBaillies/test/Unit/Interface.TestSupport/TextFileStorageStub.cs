using System.Text;
using DezignBaillies.Contracts.Persistence;

namespace TestSupport;

public class TextFileStorageStub : ITextFileStorage
{
    public (string Path, string Text, Encoding Encoding)? Saved { get; set; }
    public Exception? Error { get; set; }

    public Task SaveAsync(string path, string text, Encoding encoding)
    {
        Saved = (path, text, encoding);
        return Error is null ? Task.CompletedTask : Task.FromException(Error);
    }
}
