using System.Net;
using System.Text.RegularExpressions;
using DezignBaillies.Application;
using DezignBaillies.Application.Documentation;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Export;
using DezignBaillies.Contracts.Structure;
using ExportToFile;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public sealed class HtmlDocumentationExportTests : IDisposable
{
    private static string Trap { get; set; } = "</script><img src=x onerror=\"alert('1')\"> & |";

    private string Folder { get; set; } = Directory.CreateTempSubdirectory("DezignBaillies_").FullName;

    // The folder of the file does not exist before the export.
    private string FilePath => Path.Combine(Folder, "missing", "Été.html");
    private EntityFactory Factory { get; set; } = new();

    public void Dispose() => Directory.Delete(Folder, true);

    [Fact]
    public async Task NoTextOfTheDatabaseBecomesHtml()
    {
        var table = Factory.CreateTable("dbo", Trap, [Factory.CreateColumn(Trap, Trap, false)], null, []);
        table.Columns[0].ColumnDefault = Trap;
        table.CheckConstraints.Add(Factory.CreateCheckConstraint(Trap, Trap));
        var view = Factory.CreateView("dbo", "View", [], $"\r\n  SELECT 1\r\n{Trap}");
        view.Dependencies = Factory.CreateDependencies([table], [], [], []);
        var structure = Factory.CreateDatabaseStructure([table], [view], [], []);
        structure.TextsError = Trap;
        structure.SpecificDatabaseObjectReadings.Add(Factory.CreateSpecificDatabaseObjectReading("Sequence", "Sequences", ReadingStateEnum.Complete, null));
        structure.SpecificDatabaseObjects.Add(Factory.CreateSpecificDatabaseObject("Sequence", "dbo", "Numbers", [Factory.CreateSpecificDatabaseObjectProperty(Trap, Trap)], null));

        var page = await CreateAsync(Trap, structure);
        Assert.DoesNotContain("<img", page);
        Assert.DoesNotContain("onerror=\"", page);
        Assert.Single(Regex.Matches(page, "</script>"));

        // Each text is complete: the database 3 times, its notice, the table 4 times, its column 3 times, its check twice, the property twice and the SQL text.
        Assert.Equal(3 + 1 + 4 + 3 + 2 + 2 + 1, Regex.Matches(page, Regex.Escape(WebUtility.HtmlEncode(Trap))).Count);
        Assert.Contains("<pre>\n\n  SELECT 1\n", page);

        // The script reads the page, and never contains a text of the database.
        var script = page[page.LastIndexOf("<script>", StringComparison.Ordinal)..];
        Assert.DoesNotContain("alert", script);
        Assert.DoesNotContain("innerHTML", script);
    }

    [Fact]
    public async Task PageNeedsNothingElseAndItsLinksWork()
    {
        var tables = new[] { "a", "b" }.Select(schema => Factory.CreateTable(schema, "Item", [Factory.CreateColumn("Id", "int", false)], null, [])).ToList();
        foreach (var table in tables)
            foreach (var target in tables)
                table.ForeignKeys.Add(Factory.CreateForeignKey("FK", target, [(table.Columns[0], target.Columns[0])]));

        var page = await CreateAsync("Shop", Factory.CreateDatabaseStructure(tables, [], [], []));
        Assert.DoesNotMatch("https?:", page);
        Assert.DoesNotMatch("(src|url)\\s*[=(]", page);
        var ids = Regex.Matches(page, "id=\"([^\"]+)\"").Select(match => match.Groups[1].Value).ToList();
        Assert.Equal(ids.Distinct(), ids);
        Assert.Empty(Regex.Matches(page, "href=\"#([^\"]+)\"").Select(match => match.Groups[1].Value).Except(ids));
        Assert.Contains("<a href=\"#object-2\">b.Item</a> <span class=\"muted\">by Id</span>", page);
    }

    [Fact]
    public async Task FailureKeepsTheExistingFile()
    {
        var (first, second) = (CreateDocumentation("First", Factory.CreateDatabaseStructure([], [], [], [])), CreateDocumentation("Second", Factory.CreateDatabaseStructure([], [], [], [])));
        await ExportAsync(first);

        var text = await File.ReadAllBytesAsync(FilePath, TestContext.Current.CancellationToken);
        Assert.Equal((byte)'<', text[0]);
        await using (File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var error = await Record.ExceptionAsync(() => ExportAsync(second));
            Assert.True(error is IOException or UnauthorizedAccessException);
        }
        Assert.Equal(text, await File.ReadAllBytesAsync(FilePath, TestContext.Current.CancellationToken));

        await ExportAsync(second);
        Assert.Contains("<title>Second</title>", await File.ReadAllTextAsync(FilePath, TestContext.Current.CancellationToken));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(FilePath)!));
    }

    [Fact]
    public async Task ObjectWithoutExportWritesNothing()
    {
        var service = new ExportService(TimeProvider.System);
        Assert.False(await service.ExportAsync(Factory.CreateDatabaseStructure([], [], [], []), ExportFormatEnum.Html, FilePath));
        Assert.False(await service.ExportAsync(CreateDocumentation("Shop", Factory.CreateDatabaseStructure([], [], [], [])), (ExportFormatEnum)99, FilePath));
        Assert.Empty(Directory.GetFileSystemEntries(Folder));
    }

    [Fact]
    public async Task FileAndFolderNeverReplaceEachOther()
    {
        var service = new ExportService(TimeProvider.System);
        var documentation = CreateDocumentation("Shop", Factory.CreateDatabaseStructure([], [], [], []));
        var error = await Assert.ThrowsAsync<IOException>(() => service.ExportAsync(documentation, ExportFormatEnum.Html, Folder));
        Assert.Equal($"\"{Folder}\" is a folder, not a file.", error.Message);

        var file = Path.Combine(Folder, "mine");
        await File.WriteAllTextAsync(file, "mine", TestContext.Current.CancellationToken);
        error = await Assert.ThrowsAsync<IOException>(() => service.ExportAsync(documentation, ExportFormatEnum.Markdown, file));
        Assert.Equal($"\"{file}\" is a file, not a folder.", error.Message);
        Assert.Equal("mine", await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken));
        Assert.Single(Directory.GetFileSystemEntries(Folder));
    }

    private async Task ExportAsync(IDatabaseDocumentation documentation) =>
        Assert.True(await new ExportService(TimeProvider.System).ExportAsync(documentation, ExportFormatEnum.Html, FilePath));

    private async Task<string> CreateAsync(string name, IDatabaseStructure structure)
    {
        await ExportAsync(CreateDocumentation(name, structure));
        return await File.ReadAllTextAsync(FilePath);
    }

    private IDatabaseDocumentation CreateDocumentation(string name, IDatabaseStructure structure) =>
        new DatabaseDocumentationService(new ObjectDependencyService()).Create(Factory.CreateDatabase(1, name, null, null, null), null, structure);
}
