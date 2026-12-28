using System.Text;
using DiagramFiles;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public sealed class DiagramStorageTests : IDisposable
{
    private string Folder { get; set; } = Directory.CreateTempSubdirectory("DezignBaillies_").FullName;
    private string FilePath => Path.Combine(Folder, "Été.drawio");
    private DiagramStorage Storage { get; set; } = new();

    public void Dispose() => Directory.Delete(Folder, true);

    [Fact]
    public async Task FileContainsExactlyTheTextInUtf8()
    {
        var diagram = "<é a=\"1\">\n  €\r\n</é>\n";
        await Storage.SaveAsync(FilePath, "a much longer first diagram, replaced by the next one");
        await Storage.SaveAsync(FilePath, diagram);

        Assert.Equal(Encoding.UTF8.GetBytes(diagram), await File.ReadAllBytesAsync(FilePath, TestContext.Current.CancellationToken));
        Assert.Single(Directory.GetFiles(Folder));
    }

    [Fact]
    public async Task FailureKeepsTheExistingFile()
    {
        await Storage.SaveAsync(FilePath, "first");
        await using (File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var error = await Record.ExceptionAsync(() => Storage.SaveAsync(FilePath, "second"));
            Assert.True(error is IOException or UnauthorizedAccessException);
        }

        Assert.Equal("first", await File.ReadAllTextAsync(FilePath, TestContext.Current.CancellationToken));
        Assert.Single(Directory.GetFiles(Folder));
    }

    [Fact]
    public async Task MissingFolderIsAFailure()
    {
        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => Storage.SaveAsync(Path.Combine(Folder, "missing", "a.drawio"), "text"));
    }
}
