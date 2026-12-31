using System.IO;
using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Export;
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
        page.Show(page.Sheet!.LinkLists[^1].Value[1].Target);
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
    public async Task ExportWritesOnlyWhenTheUserAccepts()
    {
        Structures.Saved = SampleStructures.CreateStructure("Orders");
        var page = (await OpenAsync(1, true)).Documentation;
        page.Prepare();
        Assert.Equal([("HTML", "html", false), ("Markdown", "md", true)], page.ExportFormats.Select(format => (format.Name, format.FileExtension, format.HasSeveralFiles)));
        var (html, markdown) = (page.ExportFormats[0], page.ExportFormats[1]);
        var questionCount = 0;
        Func<bool> Answer(bool isAccepted) => () =>
        {
            questionCount++;
            return isAccepted;
        };

        foreach (var (format, path) in new[] { (html, "Any name.html"), (markdown, "Shop documentation") })
        {
            questionCount = 0;
            Paths.Folders["Shop documentation"] = false;
            Exports.Exported.Clear();

            // Nothing is asked when nothing can be replaced.
            Assert.Null(await page.ExportAsync(format, path, Answer(false)));
            Assert.Equal((0, 1), (questionCount, Exports.Exported.Count));
            Paths.Files.Add("Any name.html");
            Paths.Folders["Shop documentation"] = true;
            Assert.Null(await page.ExportAsync(format, path, Answer(false)));
            Assert.Equal((1, 1), (questionCount, Exports.Exported.Count));
            Assert.Null(await page.ExportAsync(format, path, Answer(true)));
            Assert.Equal((2, 2), (questionCount, Exports.Exported.Count));
            Assert.Equal((format.Format, path), (Exports.Exported[1].Format, Exports.Exported[1].Path));
            Assert.Equal("Sales", Assert.IsAssignableFrom<IDatabaseDocumentation>(Exports.Exported[1].Source).DatabaseName);
        }
    }

    [Fact]
    public async Task FailedExportGivesItsReason()
    {
        Structures.Saved = SampleStructures.CreateStructure("Orders");
        var page = (await OpenAsync(1, true)).Documentation;
        page.Prepare();
        var statuses = new List<string>();
        Status.Changed += statuses.Add;
        Task<string?> ExportAsync() => page.ExportAsync(page.ExportFormats[0], "Any name.html", () => true);

        Exports.Error = new IOException("The disk is full.");
        Assert.Equal("The disk is full.", await ExportAsync());
        Assert.Equal("The export of the documentation failed.", statuses[^1]);
        Exports.Error = new UnauthorizedAccessException("Access to 'Any name.tmp' is denied.");
        Assert.Equal("Access to this file or folder is denied.", await ExportAsync());
        (Exports.Error, Exports.IsAvailable) = (null, false);
        Assert.Equal("The HTML format is not available for the documentation.", await ExportAsync());
        Assert.Equal("The export of the documentation failed.", statuses[^1]);
        Assert.True(page.CanExport);
    }

    private static DocumentedItemViewModel GetItem(DocumentedListViewModel list, string name) => (DocumentedItemViewModel)list.Rows.Single(row => row.Name == name).Item!;
}
