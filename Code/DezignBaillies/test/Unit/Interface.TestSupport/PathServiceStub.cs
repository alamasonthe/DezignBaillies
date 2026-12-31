using DezignBaillies.Contracts.Persistence;

namespace TestSupport;

public class PathServiceStub : IPathService
{
    public IList<string> Files { get; set; } = [];

    /// <summary>The folders that exist, with whether they contain something.</summary>
    public IDictionary<string, bool> Folders { get; set; } = new Dictionary<string, bool>();

    public bool FileExists(string path) => Files.Contains(path);

    public bool FolderExists(string path) => Folders.ContainsKey(path);

    public bool FolderHasContent(string path) => Folders.TryGetValue(path, out var hasContent) && hasContent;
}
