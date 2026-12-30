using System.Text;
using DiagramFiles;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public class ScriptStorageTests
{
    [Fact]
    public async Task FileTellsItsEncodingToTheDatabaseTools()
    {
        var path = Path.Combine(Path.GetTempPath(), $"DezignBaillies_{Guid.NewGuid():N}.sql");
        try
        {
            await new ScriptStorage().SaveAsync(path, "PRINT N'\u00e9t\u00e9';\r\n");

            Assert.Equal([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("PRINT N'\u00e9t\u00e9';\r\n")], await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
