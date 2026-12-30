using System.Text;

namespace DezignBaillies.Contracts.Persistence;

public interface ITextFileStorage
{
    /// <summary>Writes a text in a file. When the writing fails, an existing file stays unchanged.</summary>
    /// <param name="encoding">It also tells whether the file starts with a byte order mark.</param>
    Task SaveAsync(string path, string text, Encoding encoding);
}
