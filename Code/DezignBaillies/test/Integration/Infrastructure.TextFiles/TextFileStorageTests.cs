using System.Text;
using TextFiles;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public sealed class TextFileStorageTests : IDisposable
{
    private string Folder { get; set; } = Directory.CreateTempSubdirectory("DezignBaillies_").FullName;
    private string FilePath => Path.Combine(Folder, "Été.drawio");
    private TextFileStorage Storage { get; set; } = new();
    private Encoding Utf8 { get; set; } = new UTF8Encoding(false);

    public void Dispose() => Directory.Delete(Folder, true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FileContainsExactlyTheTextInItsEncoding(bool hasMark)
    {
        var text = "<é a=\"1\">\n  €\r\n</é>\n";
        await Storage.SaveAsync(FilePath, "a much longer first text, replaced by the next one", Utf8);
        await Storage.SaveAsync(FilePath, text, new UTF8Encoding(hasMark));

        byte[] mark = hasMark ? [0xEF, 0xBB, 0xBF] : [];
        byte[] expected = [.. mark, .. Encoding.UTF8.GetBytes(text)];
        Assert.Equal(expected, await File.ReadAllBytesAsync(FilePath, TestContext.Current.CancellationToken));
        Assert.Single(Directory.GetFiles(Folder));
    }

    [Fact]
    public async Task FailureKeepsTheExistingFile()
    {
        await Storage.SaveAsync(FilePath, "first", Utf8);
        await using (File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var error = await Record.ExceptionAsync(() => Storage.SaveAsync(FilePath, "second", Utf8));
            Assert.True(error is IOException or UnauthorizedAccessException);
        }

        Assert.Equal("first", await File.ReadAllTextAsync(FilePath, TestContext.Current.CancellationToken));
        Assert.Single(Directory.GetFiles(Folder));
    }

    [Fact]
    public async Task ExistingFolderKeepsItsFiles()
    {
        Assert.False(Storage.Exists(FilePath));
        await Storage.SaveAsync(FilePath, "text", Utf8);
        Storage.CreateFolder(Folder);
        Storage.CreateFolder(Path.Combine(Folder, "a", "b"));
        Assert.True(Storage.Exists(FilePath));
        Assert.True(Directory.Exists(Path.Combine(Folder, "a", "b")));
        Assert.False(Storage.Exists(Folder));
    }

    [Fact]
    public async Task MissingFolderIsAFailure()
    {
        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => Storage.SaveAsync(Path.Combine(Folder, "missing", "a.drawio"), "text", Utf8));
    }
}
