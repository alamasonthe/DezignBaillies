using TextFiles;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public sealed class PathServiceTests : IDisposable
{
    private string Folder { get; set; } = Directory.CreateTempSubdirectory("DezignBaillies_").FullName;

    public void Dispose() => Directory.Delete(Folder, true);

    [Fact]
    public void FilesAndFoldersAreDistinguished()
    {
        var file = Path.Combine(Folder, "a.txt");
        Assert.Equal((false, true, false), Read(Folder));
        Assert.Equal((false, false, false), Read(file));

        File.WriteAllText(file, "");
        Assert.Equal((false, true, true), Read(Folder));
        Assert.Equal((true, false, false), Read(file));
    }

    private static (bool FileExists, bool FolderExists, bool FolderHasContent) Read(string path)
    {
        var service = new PathService();
        return (service.FileExists(path), service.FolderExists(path), service.FolderHasContent(path));
    }
}
