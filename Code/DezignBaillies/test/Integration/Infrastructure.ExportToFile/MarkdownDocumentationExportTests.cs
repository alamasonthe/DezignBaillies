using System.Text.RegularExpressions;
using DezignBaillies.Application;
using DezignBaillies.Application.Documentation;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Export;
using DezignBaillies.Contracts.Structure;
using ExportToFile;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public sealed class MarkdownDocumentationExportTests : IDisposable
{
    private string Folder { get; set; } = Directory.CreateTempSubdirectory("DezignBaillies_").FullName;
    private EntityFactory Factory { get; set; } = new();

    public void Dispose() => Directory.Delete(Folder, true);

    [Fact]
    public async Task EveryObjectHasItsOwnValidFile()
    {
        string[] names = ["Order", "ORDER", "a.Item", "b.Item", "a/b", "a|b", "a_b", "CON", "nul.txt", "..", "end.", new string('x', 300), new string('x', 299), "Été 1"];
        var paths = (await CreateAsync([.. names.Select(name => CreateTable(name))])).Select(file => file.RelativePath).ToList();

        Assert.Equal(names.Length + 1, paths.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal("index.md", paths[0]);
        Assert.All(paths.Skip(1), path => Assert.Matches("""^tables/[^<>:"/\\|?*]{0,110}[^. ]\.md$""", path));

        // The objects are in the order of their names. A name that needs no change keeps its file.
        Assert.Superset(new HashSet<string> { "tables/a.Item.md", "tables/b.Item.md", "tables/a_b.md", "tables/a_b-2.md", "tables/a_b-3.md",
            "tables/_CON.md", "tables/_nul.txt.md", "tables/_.md", "tables/end.md", "tables/ORDER.md", "tables/Order-2.md" }, paths.ToHashSet());
    }

    [Fact]
    public async Task ExportReplacesOnlyItsOwnFiles()
    {
        var documentation = new DatabaseDocumentationService(new ObjectDependencyService()).Create(Factory.CreateDatabase(1, "Shop", null, null, null), null,
            Factory.CreateDatabaseStructure([CreateTable("Order")], [], [], []));
        var service = new ExportService(TimeProvider.System);
        var (index, other) = (Path.Combine(Folder, "index.md"), Path.Combine(Folder, "mine.md"));
        await File.WriteAllTextAsync(index, "old", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(other, "mine", TestContext.Current.CancellationToken);

        Assert.True(await service.ExportAsync(documentation, ExportFormatEnum.Markdown, Folder));
        Assert.StartsWith("# Shop\n", await File.ReadAllTextAsync(index, TestContext.Current.CancellationToken));
        Assert.Equal("mine", await File.ReadAllTextAsync(other, TestContext.Current.CancellationToken));
        Assert.Equal(3, Directory.GetFiles(Folder, "*", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public async Task LinksGoToTheRightFile()
    {
        var tables = new[] { "a b(1)", "a#b", "Été" }.Select(name => CreateTable(name)).ToArray();
        foreach (var target in tables)
            tables[0].ForeignKeys.Add(Factory.CreateForeignKey("FK", target, [(tables[0].Columns[0], target.Columns[0])]));

        var files = await CreateAsync(tables);
        var paths = files.Select(file => file.RelativePath).ToHashSet();
        foreach (var (path, text) in files)
            Assert.All(Regex.Matches(text, @"\]\(([^)]*)\)").Select(match => Uri.UnescapeDataString(match.Groups[1].Value)),
                link => Assert.Contains(path == "index.md" ? link : link[3..], paths));
        Assert.Contains("## Depends on\n\n- [a b(1)](../tables/a%20b%281%29.md) by Id\n- [a\\#b](../tables/a%23b.md) by Id\n", files.Single(file => file.RelativePath == "tables/a b(1).md").Text);
    }

    [Fact]
    public async Task NoTextOfTheDatabaseChangesThePage()
    {
        var table = CreateTable("a\r\n# b", "x|y", "<b>");
        table.PrimaryKey = Factory.CreatePrimaryKey("PK", [table.Columns[0]]);
        table.Columns[0].ColumnDefault = "`a`\n| *b* \\";
        Assert.StartsWith("# a \\# b\n", (await CreateAsync(table))[1].Text);
        Assert.Contains("| Column | Type | Rules |\n| --- | --- | --- |\n| **x\\|y** | \\<b\\> | Primary key, default \\`a\\` \\| \\*b\\* \\\\ |\n", (await CreateAsync(table))[1].Text);

        var structure = Factory.CreateDatabaseStructure([], [], [], []);
        structure.SpecificDatabaseObjectReadings.Add(Factory.CreateSpecificDatabaseObjectReading("Type", "Types", ReadingStateEnum.Complete, null));
        structure.SpecificDatabaseObjects.Add(Factory.CreateSpecificDatabaseObject("Type", null, "State", [Factory.CreateSpecificDatabaseObjectProperty("Values", "'a|b',\n'c'")], "SELECT '```'\r\nFROM a\r\n"));
        var text = (await CreateAsync(structure))[1].Text;
        Assert.Contains("| Property | Value |\n| --- | --- |\n| Values | 'a\\|b', 'c' |\n", text);
        Assert.EndsWith("````sql\nSELECT '```'\nFROM a\n````\n", text);
    }

    [Fact]
    public async Task ValueThatReplacesTheNameOfATableIsNotShown()
    {
        var table = CreateTable("Generated_1");
        var replacement = Factory.CreateSpecificDatabaseObjectProperty("Completes", "dbo.Others");
        replacement.ReplacesName = true;
        table.SpecificDatabaseObjectProperties.Add(replacement);
        Assert.DoesNotContain("Completes", (await CreateAsync(table))[1].Text);
    }

    private ITable CreateTable(string name, string columnName = "Id", string dataType = "int") => Factory.CreateTable("dbo", name, [Factory.CreateColumn(columnName, dataType, false)], null, []);

    private Task<IList<(string RelativePath, string Text)>> CreateAsync(params ITable[] tables) =>
        CreateAsync(Factory.CreateDatabaseStructure(tables, [], [], []));

    // Each call has its own folder, which does not exist before the export. The index is the first file.
    private async Task<IList<(string RelativePath, string Text)>> CreateAsync(IDatabaseStructure structure)
    {
        var folder = Path.Combine(Folder, Guid.NewGuid().ToString("N"));
        var documentation = new DatabaseDocumentationService(new ObjectDependencyService()).Create(Factory.CreateDatabase(1, "Shop", null, null, null), null, structure);
        var service = new ExportService(TimeProvider.System);
        Assert.True(await service.ExportAsync(documentation, ExportFormatEnum.Markdown, folder));
        return Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
            .Select(path => (Path.GetRelativePath(folder, path).Replace('\\', '/'), File.ReadAllText(path)))
            .OrderBy(file => file.Item1 != "index.md").ToList();
    }
}
