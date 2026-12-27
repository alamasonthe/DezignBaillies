using DiagramFiles;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public sealed class DiagramStorageTests : IDisposable
{
    private string Folder { get; set; } = Path.Combine(Path.GetTempPath(), $"DezignBaillies_{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(Folder))
            Directory.Delete(Folder, true);
    }

    [Theory]
    [InlineData("Sales", "Sales.drawio")]
    [InlineData("Été 2026", "Été 2026.drawio")]
    [InlineData("a/b\\c:d*e", "a_b_c_d_e.drawio")]
    [InlineData("..\\..\\outside", "_.._outside.drawio")]
    [InlineData("con", "_con.drawio")]
    [InlineData("...", "_.drawio")]
    public async Task FileStaysInTheFolderWithASafeName(string name, string fileName)
    {
        var path = await new DiagramStorage(Folder).SaveAsync(name, "drawio", "<é/>");

        Assert.Equal(Path.Combine(Folder, fileName), path);
        Assert.Equal("<é/>", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task NewDiagramReplacesThePreviousOne()
    {
        var storage = new DiagramStorage(Folder);
        await storage.SaveAsync("Sales", "drawio", "a longer first diagram");
        var path = await storage.SaveAsync("Sales", "drawio", "second");

        Assert.Equal("second", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
        Assert.Single(Directory.GetFiles(Folder));
    }
}
