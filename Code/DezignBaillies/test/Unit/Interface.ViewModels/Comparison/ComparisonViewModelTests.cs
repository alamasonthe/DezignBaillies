using System.Text;
using DezignBaillies.Adapters;
using DezignBaillies.Application.Comparison;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.ViewModels.Comparison;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ComparisonViewModelTests
{
    private ComparisonSetup Setup { get; set; } = new();
    private static IDatabaseStructure Empty => new DatabaseStructure();

    [Fact]
    public async Task OpenedDatabaseIsTheReferenceAndOnlyItsTypeIsProposed()
    {
        Setup.Add("Dev", "one", true);
        Setup.Add("Prod", "one", true);
        Setup.Add("Other", "two", true);
        using var comparison = Setup.Create();

        await comparison.RefreshAsync(1);
        Assert.Equal(("Dev", "Prod"), (comparison.Reference?.Name, comparison.Compared?.Name));
        Assert.Equal(3, comparison.References.Count);
        Assert.Equal(["Prod"], comparison.ComparableDatabases.Select(item => item.Name));
        Assert.Equal("No difference. \"Dev\" and \"Prod\" have the same structure.", comparison.Message);

        await comparison.SwapAsync();
        Assert.Equal(("Prod", "Dev"), (comparison.Reference?.Name, comparison.Compared?.Name));

        comparison.Reference = comparison.References.Single(item => item.Name == "Other");
        Assert.Null(comparison.Compared);
        Assert.False(comparison.CanSwap);
        Assert.Contains("same type", comparison.Message);
    }

    [Fact]
    public async Task EachEmptyStateTellsWhatToDo()
    {
        using var comparison = Setup.Create();
        await comparison.RefreshAsync();
        Assert.StartsWith("Two saved databases are needed.", comparison.Message);

        Setup.Add("Dev", "one", true);
        Setup.Add("Prod", "one", false);
        Setup.Add("Test", "one", true);
        await comparison.RefreshAsync();
        Assert.StartsWith("Choose the reference", comparison.Message);

        comparison.Reference = comparison.References.Single(item => item.Name == "Dev");
        Assert.Equal("Choose the database to compare with \"Dev\".", comparison.Message);

        comparison.Compared = comparison.ComparableDatabases.Single(item => item.Name == "Prod");
        Assert.StartsWith("\"Prod\" was never analyzed.", comparison.Message);
        Assert.True(comparison.CanAnalyze);
        Assert.False(comparison.List.HasResult);
        Assert.Equal(0, Setup.Service.CallCount);
    }

    [Fact]
    public async Task DifferencesAreGroupedAndNamedFromTheReference()
    {
        using var comparison = await Setup.CreateWithDifferencesAsync();

        Assert.Equal(
            [
                "0  Tables (3) ", "1  dbo.Areas Only in Dev", "1  dbo.Orders (2) ",
                "0  Views (1) ", "0  Not completely read (1) "
            ],
            comparison.List.Rows.Select(row => $"{row.Level} {row.Kind} {row.Name}{row.CountText} {row.Result}"));
        Assert.Equal(["Only in Dev (1)", "Only in Prod (1)", "Different (2)", "Cannot be compared (0)"], comparison.List.Filters.Select(filter => filter.Text));
        Assert.Equal(("4 differences", "Some parts could not be compared: see the end of the list."), (comparison.List.Summary, comparison.Notice));
        Assert.Equal("Table dbo.Areas, Only in Dev", comparison.List.Rows[1].Description);

        // The first difference is already shown.
        Assert.Same(comparison.List.Rows[1], comparison.List.SelectedRow);
        Assert.Equal("It exists in \"Dev\", but not in \"Prod\".", comparison.Details.Explanation);
        Assert.Equal(("int", ""), (comparison.Details.Properties[0].ReferenceText, comparison.Details.Properties[0].ComparedText));
    }

    [Fact]
    public async Task SearchAndFiltersKeepTheHeadingsAndTheSelection()
    {
        using var comparison = await Setup.CreateWithDifferencesAsync();
        comparison.List.Expand(comparison.List.Rows.Single(row => row.Name == "dbo.Orders"), true);
        var selected = comparison.List.Rows.Single(row => row.Name == "IX_Orders");
        comparison.List.SelectedRow = selected;

        // The words may be in the table and in its part.
        comparison.List.Search = "orders index";
        Assert.Equal(["Tables", "dbo.Orders", "IX_Orders"], comparison.List.Rows.Select(row => row.Name));
        Assert.Same(selected.Difference, comparison.List.SelectedRow?.Difference);

        comparison.List.Search = "";
        comparison.List.Filters.Single(filter => filter.State == DifferenceEnum.Different).IsShown = false;
        Assert.Equal(["Tables", "dbo.Areas", "dbo.Orders", "IX_Orders", "Not completely read"], comparison.List.Rows.Select(row => row.Name));

        Assert.Equal(("2 of 4 differences", "Filter (2 hidden)"), (comparison.List.Summary, comparison.List.FilterText));

        comparison.List.Search = "nothing";
        Assert.Equal("No differences match your search and your choices.", comparison.Message);
        Assert.False(comparison.Details.HasSelection);
    }

    [Fact]
    public async Task SectionsAndObjectsHideAndShowWhatIsBelow()
    {
        using var comparison = await Setup.CreateWithDifferencesAsync();
        string[] Names() => [.. comparison.List.Rows.Select(row => row.Name)];
        void Expand(string name, bool isExpanded) => comparison.List.Expand(comparison.List.Rows.Single(row => row.Name == name), isExpanded);

        Expand("dbo.Orders", true);
        Assert.Equal(["Tables", "dbo.Areas", "dbo.Orders", "Id", "IX_Orders", "Views"], Names().Take(6));
        Assert.Equal(("dbo.Orders", "Table dbo.Orders", false), (comparison.List.SelectedRow?.Name, comparison.Details.Title, comparison.Details.HasDetails));
        Assert.StartsWith("It exists in both databases, but these parts are not the same.", comparison.Details.Explanation);
        Assert.Equal("Table dbo.Orders, 2 differences, expanded", comparison.List.SelectedRow?.Description);

        Expand("Tables", false);
        Assert.Equal(["Tables", "Views", "Not completely read"], Names());
        Assert.Equal(("Tables", "Tables, 3 differences, collapsed"), (comparison.Details.Title, comparison.List.SelectedRow?.Description));

        // A search shows what it finds, and the list is the same again after it.
        comparison.List.Search = "index";
        Assert.Equal(["Tables", "dbo.Orders", "IX_Orders"], Names());
        Expand("dbo.Orders", false);
        Assert.Equal(["Tables", "dbo.Orders"], Names());
        comparison.List.Search = "";
        Assert.Equal(["Tables", "Views", "Not completely read"], Names());
        Expand("Tables", true);
        Assert.Contains("IX_Orders", Names());
    }

    [Fact]
    public async Task OneSectionIsOpenAndTheOtherHeadingsStayAroundIt()
    {
        using var comparison = await Setup.CreateWithDifferencesAsync();
        var list = comparison.List;
        string Show() => string.Join(" | ", new[] { list.HeadingsAbove, list.OpenRows, list.HeadingsBelow }.Select(rows => string.Join(", ", rows.Select(row => row.Name))));
        Assert.Equal("Tables | dbo.Areas, dbo.Orders | Views, Not completely read", Show());

        list.Expand(list.HeadingsBelow[0], true);
        Assert.Equal("Tables, Views | dbo.OrderList | Not completely read", Show());
        Assert.Equal("dbo.OrderList", list.SelectedRow?.Name);

        // A search opens every section that has a result, and the open one is the same after it.
        list.Search = "dbo";
        Assert.Equal(" | Tables, dbo.Areas, dbo.Orders, Id, IX_Orders, Views, dbo.OrderList | ", Show());
        list.Search = "";
        Assert.Equal("Tables, Views | dbo.OrderList | Not completely read", Show());

        list.Expand(list.HeadingsAbove[1], false);
        Assert.Equal("Tables, Views, Not completely read |  | ", Show());
    }

    [Fact]
    public async Task AllTheNumbersCountTheSameDifferences()
    {
        using var comparison = await Setup.CreateWithDifferencesAsync();
        static int Read(ComparisonRowViewModel row) => row.Count ?? 1;

        foreach (var search in new[] { "", "orders", "index", "dbo", "nothing" })
        {
            comparison.List.Search = search;
            var isSearching = search.Length > 0;
            for (var choice = 0; choice < 1 << comparison.List.Filters.Count; choice++)
            {
                for (var index = 0; index < comparison.List.Filters.Count; index++)
                    comparison.List.Filters[index].IsShown = (choice & (1 << index)) != 0;

                var rows = comparison.List.Rows.TakeWhile(row => row.Name != "Not completely read").ToList();
                var expected = comparison.List.Filters.Where(filter => filter.IsShown).Sum(filter => filter.Count);
                Assert.Equal(expected, rows.Where(row => row.Level == 0).Sum(row => Read(row)));
                Assert.Equal(isSearching ? expected : rows.FirstOrDefault(row => row.IsExpanded)?.Count ?? 0, rows.Where(row => row.Level == 1).Sum(row => Read(row)));
                Assert.All(rows.Where(row => row.Parts.Count > 0), row => Assert.Equal(row.Parts.Count, Read(row)));
            }
        }
    }

    [Fact]
    public async Task LongDatabaseNamesKeepTheirEnd()
    {
        Setup.Add("EntityFrameworkWarehouseDevelopment", "one", true);
        Setup.Add("EntityFrameworkWarehouseProduction", "one", true);
        using var comparison = Setup.Create();
        await comparison.RefreshAsync(1);

        Assert.Equal(["Only in EntityFram…seDevelopment (0)", "Only in EntityFram…useProduction (0)"], comparison.List.Filters.Take(2).Select(filter => filter.ShortText));
        Assert.Equal("Only in EntityFrameworkWarehouseProduction (0)", comparison.List.Filters[1].Text);
        Assert.All(comparison.List.Filters, filter => Assert.False(filter.IsUseful));
    }

    [Fact]
    public async Task ValuesTellWhatIsMissingAndWhatWasNotRead()
    {
        using var comparison = await Setup.CreateWithDifferencesAsync();
        comparison.List.SelectedRow = comparison.List.Rows.Single(row => row.Name == "dbo.Orders");
        Assert.Equal(["Id", "IX_Orders"], comparison.Details.Parts.Select(part => part.Name));
        Assert.Equal([("int, Default value: None", "bigint, Default value: Not read"), ("None", "Exists")], comparison.Details.Parts.Select(part => (part.ReferenceSummary, part.ComparedSummary)));
        comparison.List.OpenPart(comparison.Details.Parts[0]);
        Assert.Equal(("Id", true), (comparison.List.SelectedRow?.Name, comparison.List.Rows.Contains(comparison.List.SelectedRow!)));

        Assert.Equal("Field Id of dbo.Orders", comparison.Details.Title);
        Assert.Equal(["Type: int > bigint, True", "Default value: None > Not read, False"],
            comparison.Details.Properties.Select(property => $"{property.Name}: {property.ReferenceText} > {property.ComparedText}, {property.IsDifferent}"));
        Assert.Null(comparison.Details.Lines);

        // The text is shown line by line instead.
        comparison.List.Expand(comparison.List.Rows.Single(row => row.Name == "Views"), true);
        Assert.Equal("dbo.OrderList", comparison.List.SelectedRow?.Name);
        Assert.Empty(comparison.Details.Properties);
        Assert.Equal([("SELECT 1", "SELECT 2", true)], comparison.Details.Lines);
    }

    [Fact]
    public async Task AnalyzeBothComparesOnceAndTellsTheFailure()
    {
        using var comparison = await Setup.CreateWithDifferencesAsync();
        Setup.Service.CallCount = 0;
        await comparison.AnalyzeAsync();
        Assert.Equal((2, 1, ""), (Setup.Structures.CallCount, Setup.Service.CallCount, comparison.Reference?.ErrorText));

        Setup.Structures.Analysis = () => throw new InvalidOperationException("The server is stopped.");
        await comparison.AnalyzeAsync();
        Assert.Equal("The last analysis failed: The server is stopped.", comparison.Reference?.ErrorText);
        Assert.True(comparison.List.HasResult);
        Assert.True(comparison.CanAnalyze);
    }

    [Fact]
    public void SummaryTellsWhatThePartIsAndWhatChanges()
    {
        static PropertyDifference Property(string name, string? reference, string? compared) =>
            new() { Name = name, ReferenceValue = reference, ComparedValue = compared, State = reference == compared ? PropertyStateEnum.Same : PropertyStateEnum.Different };
        static (string, string) Summarize(DifferenceEnum state, params IPropertyDifference[] properties)
        {
            var difference = new Difference { Kind = "Field", Name = "Email", State = state, Properties = properties };
            return (PropertyDifferenceAdapter.GetSummary(difference, true), PropertyDifferenceAdapter.GetSummary(difference, false));
        }

        Assert.Equal(("nvarchar(200), required", "nvarchar(200), accepts NULL"),
            Summarize(DifferenceEnum.Different, Property("Type", "nvarchar(200)", "nvarchar(200)"), Property("Accepts NULL", "No", "Yes"), Property("Computed", "No", "No")));
        Assert.Equal(("int, required, Default value: 0", "None"),
            Summarize(DifferenceEnum.OnlyInReference, Property("Type", "int", null), Property("Accepts NULL", "No", null), Property("Default value", "0", null), Property("Computed", "No", null)));
        Assert.Equal(("Number, unique", "Number, not unique"), Summarize(DifferenceEnum.Different, Property("Fields", "Number", "Number"), Property("Unique", "Yes", "No")));
    }

    [Fact]
    public async Task EveryNewPairTellsWhenItWasRead()
    {
        using var comparison = await Setup.CreateWithDifferencesAsync();
        Assert.Equal("Dev was read on an unknown date, Prod on an unknown date. Changes made since then are not shown.", comparison.AlertText);
        Assert.NotEmpty(comparison.Notice);

        // The same message tells that an analysis is too old.
        Setup.Service.Result!.IsComparedOutdated = true;
        await comparison.RefreshAsync();
        Assert.EndsWith("\"Prod\" was analyzed by an older version of the application, so some differences may be missing.", comparison.AlertText);
        Assert.Equal((true, "4 differences", ""), (comparison.List.HasResult, comparison.List.Summary, comparison.Notice));

        // The user decides, and is not asked again for these two databases.
        comparison.HideAlert();
        await comparison.SwapAsync();
        Assert.Equal((false, ""), (comparison.IsAlertShown, comparison.AlertText));
        Assert.NotEmpty(comparison.Notice);

        Setup.Databases.Add("Test", "one", new DateTimeOffset(2020, 5, 12, 12, 0, 0, TimeSpan.Zero));
        Setup.Structures.TableCounts[3] = 1;
        await comparison.RefreshAsync();
        comparison.Compared = comparison.ComparableDatabases.Single(item => item.Name == "Test");
        Assert.Contains($", Test on {new DateTime(2020, 5, 12).ToShortDateString()}.", comparison.AlertText);

        // Reading again hides it, except after a failure.
        Setup.Structures.Analysis = () => throw new InvalidOperationException("Stopped.");
        await comparison.AnalyzeAsync();
        Assert.True(comparison.IsAlertShown);
        Setup.Structures.Analysis = () => Task.FromResult<IDatabaseStructure>(new DatabaseStructure());
        await comparison.AnalyzeAsync();
        Assert.Equal((false, "Read both again"), (comparison.IsAlertShown, comparison.ReadAgainText));
    }

    [Fact]
    public async Task FailedComparisonIsExplained()
    {
        Setup.Service.Error = new InvalidOperationException("The file is locked.");
        using var comparison = await Setup.CreateWithDifferencesAsync();

        Assert.Equal("The databases could not be compared: The file is locked.", comparison.Message);
        Assert.False(comparison.List.HasResult);
    }

    #region Script

    [Fact]
    public async Task ScriptFollowsTheChoicesUntilTheUserChangesIt()
    {
        using var comparison = await Setup.CreateWithDifferencesAsync();
        var script = comparison.Choices.Script;
        script.CheckDelay = TimeSpan.Zero;
        Assert.Equal((true, false, "Create migration script from Dev to Prod"), (comparison.Choices.CanCreateScript, comparison.Choices.CanChoose, comparison.Choices.CreateScriptText));

        await comparison.Choices.OpenScriptAsync();
        Assert.Equal(("Migration script to run on Prod", "Areas,Id,IX_Orders,OrderList"), (script.Title, script.Text));
        Assert.Matches(@"^Migration Dev Prod \d{8}$", script.FileName);
        Assert.Equal("4 of 4 differences in the script", comparison.Choices.ChoiceText);
        Assert.False(comparison.Choices.CanCreateScript);

        // A choice also changes the lines above and below it.
        ComparisonRowViewModel Row(string name) => comparison.List.Rows.Single(row => row.Name == name);
        Row("dbo.Orders").Parts[0].IsChosen = false;
        await WaitAsync(() => script.Text == "Areas,IX_Orders,OrderList");
        Assert.Equal((null, null, true), (Row("Tables").IsChosen, Row("dbo.Orders").IsChosen, Row("Views").IsChosen));
        Row("Tables").IsChosen = false;
        await WaitAsync(() => script.Text == "Areas,Id,IX_Orders,OrderList");
        Row("Tables").IsChosen = false;
        await WaitAsync(() => script.Text == "OrderList");
        Assert.All(Row("dbo.Orders").Parts, part => Assert.False(part.IsChosen));
        Assert.False(Row("Not completely read").CanChoose);

        // A new analysis keeps the choices, and the text of the user is never replaced without asking.
        await comparison.RefreshAsync();
        Assert.Equal("OrderList", script.Text);
        script.Text = "mine";
        Row("dbo.Areas").IsChosen = true;
        Assert.Equal(("mine", true, true), (script.Text, script.IsOutdated, script.HasUnsavedChanges));
        await script.WriteAgainAsync();
        Assert.Equal(("Areas,OrderList", false, false), (script.Text, script.IsOutdated, script.HasUnsavedChanges));

        await comparison.SwapAsync();
        Assert.Equal(("Migration script to run on Dev", "Areas,Id,IX_Orders,OrderList"), (script.Title, script.Text));

        // Nothing is left to do.
        Setup.Service.Result = new DatabaseComparison { Reference = Empty, Compared = Empty };
        await comparison.RefreshAsync();
        Assert.False(script.IsOpen);
    }

    [Fact]
    public async Task TheStateNeverTellsMoreThanWhatWasChecked()
    {
        using var comparison = await Setup.CreateWithDifferencesAsync();
        var script = comparison.Choices.Script;
        script.CheckDelay = TimeSpan.Zero;
        await comparison.Choices.OpenScriptAsync();
        await script.Checking;
        Assert.StartsWith("No syntax error found.", script.State);

        script.Text = "wrong";
        await script.Checking;
        Assert.Equal("Syntax error, line 1: Not understood.", script.State);

        script.Syntax = null;
        script.Text = "other";
        await script.Checking;
        Assert.Equal("The syntax cannot be checked for this type of database.", script.State);

        script.Close();
        Setup.Migrations.Error = new InvalidOperationException("Out of memory.");
        await comparison.Choices.OpenScriptAsync();
        Assert.Equal("The script could not be written: Out of memory.", script.State);

        script.Close();
        (Setup.Migrations.Error, Setup.Migrations.IsAvailable) = (null, false);
        await comparison.Choices.OpenScriptAsync();
        Assert.Equal("A script cannot be written yet for this type of database.", script.State);
        Assert.False(comparison.Choices.CanChoose);
    }

    [Fact]
    public async Task SavedChangesAreNotAskedAgain()
    {
        using var comparison = await Setup.CreateWithDifferencesAsync();
        var script = comparison.Choices.Script;
        await comparison.Choices.OpenScriptAsync();
        script.Text = "mine";
        Setup.Scripts.Error = new UnauthorizedAccessException();
        Assert.Equal("Access to this file or folder is denied.", await script.SaveAsync("a.sql"));
        Assert.True(script.HasUnsavedChanges);

        Setup.Scripts.Error = null;
        Assert.Null(await script.SaveAsync("a.sql"));
        Assert.Equal(("mine", false), (Setup.Scripts.Saved?.Text, script.HasUnsavedChanges));
        script.Text = "again";
        Assert.True(script.HasUnsavedChanges);
    }

    [Fact]
    public async Task FileHasTheEncodingOfTheDialectThatWroteTheScript()
    {
        var script = new MigrationScriptViewModel(Setup.Scripts, Setup.Status);
        await script.OpenAsync("Dev", "Prod", new SqlSyntaxStub { ScriptEncoding = Encoding.Unicode }, () => "first");
        script.Text = "mine";
        await script.TakeAsync("Other dev", "Other prod", new SqlSyntaxStub { ScriptEncoding = Encoding.UTF32 }, () => "second");

        // The text of the user still belongs to the first dialect.
        await script.SaveAsync("a.sql");
        Assert.Equal(("a.sql", "mine", Encoding.Unicode), Setup.Scripts.Saved);

        await script.WriteAgainAsync();
        await script.SaveAsync("a.sql");
        Assert.Equal(("a.sql", "second", Encoding.UTF32), Setup.Scripts.Saved);
    }

    // A check box cannot be awaited.
    private static async Task WaitAsync(Func<bool> isDone)
    {
        for (var attempt = 0; attempt < 200 && !isDone(); attempt++)
            await Task.Delay(10, TestContext.Current.CancellationToken);
        Assert.True(isDone());
    }

    #endregion
}
