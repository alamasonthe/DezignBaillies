using System.IO;
using DezignBaillies.Contracts.Documentation;
using DezignBaillies.ViewModels.Workspace;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DocumentationViewModelTests : WorkspaceTestBase
{
    [Fact]
    public async Task SheetFollowsTheLinksAndTheAnalyses()
    {
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        var workspace = await OpenAsync(1, true);
        var page = workspace.Documentation;
        Assert.Equal((null, false, ""), (page.Documentation, page.CanExport, workspace.DocumentationMessage));

        page.Prepare();
        Assert.Equal((true, false, true), (page.IsOverviewShown, page.IsSheetShown, page.CanExport));
        Assert.Equal("5 tables, 4 views, 3 procedures, 2 functions", page.Documentation!.Summary);
        Assert.Equal(["Tables", "Table1", "Table2", "Table3", "Table4", "Table5", "Views", "Procedures", "Functions"], page.Chapters.Rows.Select(row => row.Name));

        // A link to another kind of objects opens its chapter on the left. The overview stays as it was.
        page.Show(GetItem(page.Objects, "Table2").Sheet);
        (page.AreDetailsShown, page.IsSqlShown) = (true, true);
        page.Show(page.Sheet!.LinkLists[^1].Links[1].Target);
        Assert.Equal(("Refresh", "procedure", "Refresh"), (page.Sheet!.Name, page.SheetFacts, page.Objects.SelectedRow!.Name));
        Assert.Equal((false, false), (page.AreDetailsShown, page.IsSqlShown));
        Assert.Equal("Refresh", Assert.Single(page.Objects.Rows, row => row.Item?.IsSelected == true).Name);
        Assert.Contains("Table1", page.Chapters.Rows.Select(row => row.Name));

        // The same object is shown again after an analysis. Without it, the page returns to the overview.
        var previous = page.Sheet;
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        await AnalyzeAgainAsync(workspace);
        Assert.Equal("Refresh", page.Sheet!.Name);
        Assert.NotSame(previous, page.Sheet);
        Structures.Saved = SampleStructures.CreateChain();
        await AnalyzeAgainAsync(workspace);
        Assert.True(page.IsOverviewShown);
    }

    [Fact]
    public async Task SearchFindsTheObjectsOfAllTheChapters()
    {
        Structures.Saved = SampleStructures.CreateChainWithViewsProceduresAndFunctions();
        var page = (await OpenAsync(1, true)).Documentation;
        page.Prepare();
        page.Objects.Search = "to";
        Assert.Equal(["Totals", "GetTotal"], page.Objects.Rows.Where(row => row.Item is not null).Select(row => row.Name));
        page.Show(page.Documentation!.Chapters[0].Sheets[0]);
        Assert.Equal("to", page.Objects.Search);
        page.Objects.Search = "nothing";
        Assert.True(page.Objects.HasNoMatch);
    }

    [Fact]
    public async Task ExportWritesTheFilesOnlyWhenTheUserAccepts()
    {
        Structures.Saved = SampleStructures.CreateStructure("Orders");
        var folder = Path.GetFullPath("Shop documentation");
        ExportedFiles.Files.Add(Path.Combine(folder, "index.md"), "old");
        ExportedFiles.Files.Add(Path.Combine(folder, "mine.md"), "mine");
        var page = (await OpenAsync(1, true)).Documentation;
        page.Prepare();

        var (files, existingCount) = await page.CreateFilesAsync(new FormatStub(), folder);
        Assert.Equal((2, 1, "old"), (files.Count, existingCount, ExportedFiles.Files[Path.Combine(folder, "index.md")]));
        Assert.Null(await page.SaveAsync(files, folder));
        Assert.Equal([folder, Path.Combine(folder, "tables")], ExportedFiles.Folders);
        Assert.Equal(["Sales", "mine", "1"], ExportedFiles.Files.Values);

        // The path of an only file is the one that the user chose.
        var file = Path.GetFullPath("Any name.txt");
        Assert.Equal(file, (await page.CreateFilesAsync(new FormatStub { FileExtension = "txt" }, file)).Files[0].Path);

        ExportedFiles.Error = new IOException("The disk is full.");
        Assert.Equal("The disk is full.", await page.SaveAsync(files, folder));
        Assert.True(page.CanExport);
    }

    private static DocumentedItemViewModel GetItem(DocumentedListViewModel list, string name) => (DocumentedItemViewModel)list.Rows.Single(row => row.Name == name).Item!;

    private sealed class FormatStub : IDocumentationFormat
    {
        public string Name { get; set; } = "Text";
        public string? FileExtension { get; set; }

        public IList<(string RelativePath, string Text)> CreateFiles(IDatabaseDocumentation documentation) =>
            [("index.md", documentation.DatabaseName), ("tables/Orders.md", $"{documentation.Chapters[0].Sheets.Count}")];
    }
}
