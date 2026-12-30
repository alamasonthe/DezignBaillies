using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Comparison;
using DezignBaillies.ViewModels.Databases;
using DezignBaillies.Application;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Comparison;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Views.Controls;
using DezignBaillies.Views.DialogHost;
using DezignBaillies.Views.PageHost;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ComparisonViewModelTests
{
    private ServiceStub Service { get; set; } = new();
    private DatabaseListViewModelTests.DatabasesStub Databases { get; set; } = new();
    private MigrationStub Migrations { get; set; } = new();
    private StatusService Status { get; set; } = new();
    private ScriptStorageStub Scripts { get; set; } = new();
    private static IDatabaseStructure Empty => new EntityFactory().CreateDatabaseStructure([]);
    private AnalysisServiceTests.StructuresStub Structures { get; set; } =
        new() { Analysis = () => Task.FromResult(new EntityFactory().CreateDatabaseStructure([])) };

    [Fact]
    public async Task OpenedDatabaseIsTheReferenceAndOnlyItsTypeIsProposed()
    {
        Add("Dev", "one", true);
        Add("Prod", "one", true);
        Add("Other", "two", true);
        using var comparison = Create();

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
        using var comparison = Create();
        await comparison.RefreshAsync();
        Assert.StartsWith("Two saved databases are needed.", comparison.Message);

        Add("Dev", "one", true);
        Add("Prod", "one", false);
        Add("Test", "one", true);
        await comparison.RefreshAsync();
        Assert.StartsWith("Choose the reference", comparison.Message);

        comparison.Reference = comparison.References.Single(item => item.Name == "Dev");
        Assert.Equal("Choose the database to compare with \"Dev\".", comparison.Message);

        comparison.Compared = comparison.ComparableDatabases.Single(item => item.Name == "Prod");
        Assert.StartsWith("\"Prod\" was never analyzed.", comparison.Message);
        Assert.True(comparison.CanAnalyze);
        Assert.False(comparison.List.HasResult);
        Assert.Equal(0, Service.CallCount);
    }

    [Fact]
    public async Task DifferencesAreGroupedAndNamedFromTheReference()
    {
        using var comparison = await CreateWithDifferencesAsync();

        Assert.Equal(
            [
                "0  Tables (3) ", "1  dbo.Areas Only in Dev", "1  dbo.Orders (2) ",
                "0  Views (1) ", "1  dbo.OrderList Different", "0  Not completely read (1) ", "1  Triggers Cannot be compared"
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
        using var comparison = await CreateWithDifferencesAsync();
        comparison.List.Expand(comparison.List.Rows.Single(row => row.Name == "dbo.Orders"), true);
        var selected = comparison.List.Rows.Single(row => row.Name == "IX_Orders");
        comparison.List.SelectedRow = selected;

        // The words may be in the table and in its part.
        comparison.List.Search = "orders index";
        Assert.Equal(["Tables", "dbo.Orders", "IX_Orders"], comparison.List.Rows.Select(row => row.Name));
        Assert.Same(selected.Difference, comparison.List.SelectedRow?.Difference);

        comparison.List.Search = "";
        comparison.List.Filters.Single(filter => filter.State == DifferenceEnum.Different).IsShown = false;
        Assert.Equal(["Tables", "dbo.Areas", "dbo.Orders", "IX_Orders", "Not completely read", "Triggers"], comparison.List.Rows.Select(row => row.Name));

        Assert.Equal(("2 of 4 differences", "Filter (2 hidden)"), (comparison.List.Summary, comparison.List.FilterText));

        comparison.List.Search = "nothing";
        Assert.Equal("No differences match your search and your choices.", comparison.Message);
        Assert.False(comparison.Details.HasSelection);
    }

    [Fact]
    public async Task SectionsAndObjectsHideAndShowWhatIsBelow()
    {
        using var comparison = await CreateWithDifferencesAsync();
        string[] Names() => [.. comparison.List.Rows.Select(row => row.Name)];
        void Expand(string name, bool isExpanded) => comparison.List.Expand(comparison.List.Rows.Single(row => row.Name == name), isExpanded);

        Expand("dbo.Orders", true);
        Assert.Equal(["Tables", "dbo.Areas", "dbo.Orders", "Id", "IX_Orders", "Views"], Names().Take(6));
        Assert.Equal(("dbo.Orders", "Table dbo.Orders", false), (comparison.List.SelectedRow?.Name, comparison.Details.Title, comparison.Details.HasDetails));
        Assert.StartsWith("It exists in both databases, but these parts are not the same.", comparison.Details.Explanation);
        Assert.Equal("Table dbo.Orders, 2 differences, expanded", comparison.List.SelectedRow?.Description);

        Expand("Tables", false);
        Assert.Equal(["Tables", "Views", "dbo.OrderList"], Names().Take(3));
        Assert.Equal(("Tables", "Tables, 3 differences, collapsed"), (comparison.Details.Title, comparison.List.SelectedRow?.Description));

        // A search shows what it finds, and the list is the same again after it.
        comparison.List.Search = "index";
        Assert.Equal(["Tables", "dbo.Orders", "IX_Orders"], Names());
        Expand("dbo.Orders", false);
        Assert.Equal(["Tables", "dbo.Orders"], Names());
        comparison.List.Search = "";
        Assert.Equal(["Tables", "Views", "dbo.OrderList"], Names().Take(3));
        Expand("Tables", true);
        Assert.Contains("IX_Orders", Names());
    }

    [Fact]
    public async Task AllTheNumbersCountTheSameDifferences()
    {
        using var comparison = await CreateWithDifferencesAsync();
        static int Read(ComparisonRowViewModel row) => row.Count ?? 1;

        foreach (var search in new[] { "", "orders", "index", "dbo", "nothing" })
        {
            comparison.List.Search = search;
            for (var choice = 0; choice < 1 << comparison.List.Filters.Count; choice++)
            {
                for (var index = 0; index < comparison.List.Filters.Count; index++)
                    comparison.List.Filters[index].IsShown = (choice & (1 << index)) != 0;

                var rows = comparison.List.Rows.TakeWhile(row => row.Name != "Not completely read").ToList();
                var expected = comparison.List.Filters.Where(filter => filter.IsShown).Sum(filter => filter.Count);
                Assert.Equal(expected, rows.Where(row => row.Level == 0).Sum(row => Read(row)));
                Assert.Equal(expected, rows.Where(row => row.Level == 1).Sum(row => Read(row)));
                Assert.All(rows.Where(row => row.Parts.Count > 0), row => Assert.Equal(row.Parts.Count, Read(row)));
            }
        }
    }

    [Fact]
    public async Task LongDatabaseNamesKeepTheirEnd()
    {
        Add("EntityFrameworkWarehouseDevelopment", "one", true);
        Add("EntityFrameworkWarehouseProduction", "one", true);
        using var comparison = Create();
        await comparison.RefreshAsync(1);

        Assert.Equal(["Only in EntityFram…seDevelopment (0)", "Only in EntityFram…useProduction (0)"], comparison.List.Filters.Take(2).Select(filter => filter.ShortText));
        Assert.Equal("Only in EntityFrameworkWarehouseProduction (0)", comparison.List.Filters[1].Text);
        Assert.All(comparison.List.Filters, filter => Assert.False(filter.IsUseful));
    }

    [Fact]
    public async Task ValuesTellWhatIsMissingAndWhatWasNotRead()
    {
        using var comparison = await CreateWithDifferencesAsync();
        comparison.List.SelectedRow = comparison.List.Rows.Single(row => row.Name == "dbo.Orders");
        Assert.Equal(["Id", "IX_Orders"], comparison.Details.Parts.Select(part => part.Name));
        comparison.List.OpenPart(comparison.Details.Parts[0]);
        Assert.Equal(("Id", true), (comparison.List.SelectedRow?.Name, comparison.List.Rows.Contains(comparison.List.SelectedRow!)));

        Assert.Equal("Field Id of dbo.Orders", comparison.Details.Title);
        Assert.Equal(["Type: int > bigint, True", "Default value: None > Not read, False"],
            comparison.Details.Properties.Select(property => $"{property.Name}: {property.ReferenceText} > {property.ComparedText}, {property.IsDifferent}"));
        Assert.Null(comparison.Details.Lines);

        // The text is shown line by line instead.
        comparison.List.SelectedRow = comparison.List.Rows.Single(row => row.Name == "dbo.OrderList");
        Assert.Empty(comparison.Details.Properties);
        Assert.Equal([("SELECT 1", "SELECT 2", true)], comparison.Details.Lines);
    }

    [Fact]
    public async Task AnalyzeBothComparesOnceAndTellsTheFailure()
    {
        using var comparison = await CreateWithDifferencesAsync();
        Service.CallCount = 0;
        await comparison.AnalyzeAsync();
        Assert.Equal((2, 1, ""), (Structures.CallCount, Service.CallCount, comparison.Reference?.ErrorText));

        Structures.Analysis = () => throw new InvalidOperationException("The server is stopped.");
        await comparison.AnalyzeAsync();
        Assert.Equal("The last analysis failed: The server is stopped.", comparison.Reference?.ErrorText);
        Assert.True(comparison.List.HasResult);
        Assert.True(comparison.CanAnalyze);
    }

    [Fact]
    public async Task OldAnalysisIsComparedAllTheSame()
    {
        using var comparison = await CreateWithDifferencesAsync();
        Assert.False(comparison.HasOldAnalysis);

        Service.Result!.IsComparedOutdated = true;
        await comparison.RefreshAsync();
        Assert.StartsWith("\"Prod\" was analyzed by an older version of the application", comparison.OldAnalysisText);
        Assert.Equal((true, "4 differences", ""), (comparison.List.HasResult, comparison.List.Summary, comparison.Notice));

        // The user decides, and is not asked again.
        comparison.AcceptOldAnalyses();
        await comparison.RefreshAsync();
        Assert.False(comparison.HasOldAnalysis);
        Assert.NotEmpty(comparison.Notice);
    }

    [Fact]
    public async Task FailedComparisonIsExplained()
    {
        Service.Error = new InvalidOperationException("The file is locked.");
        using var comparison = await CreateWithDifferencesAsync();

        Assert.Equal("The databases could not be compared: The file is locked.", comparison.Message);
        Assert.False(comparison.List.HasResult);
    }

    #region Script

    [Fact]
    public async Task ScriptFollowsTheChoicesUntilTheUserChangesIt()
    {
        using var comparison = await CreateWithDifferencesAsync();
        var script = comparison.Choices.Script;
        script.CheckDelay = TimeSpan.Zero;
        Assert.Equal((true, false, "Create migration script from Dev to Prod"), (comparison.Choices.CanCreateScript, comparison.Choices.CanChoose, comparison.Choices.CreateScriptText));

        await comparison.Choices.OpenScriptAsync();
        Assert.Equal(("Script to run on Prod", "Areas,Id,IX_Orders,OrderList"), (script.Title, script.Text));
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
        Assert.Equal(("Script to run on Dev", "Areas,Id,IX_Orders,OrderList"), (script.Title, script.Text));

        // Nothing is left to do.
        Service.Result = new DatabaseComparison { Reference = Empty, Compared = Empty };
        await comparison.RefreshAsync();
        Assert.False(script.IsOpen);
    }

    [Fact]
    public async Task TheStateNeverTellsMoreThanWhatWasChecked()
    {
        using var comparison = await CreateWithDifferencesAsync();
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
        Migrations.Error = new InvalidOperationException("Out of memory.");
        await comparison.Choices.OpenScriptAsync();
        Assert.Equal("The script could not be written: Out of memory.", script.State);

        script.Close();
        (Migrations.Error, Migrations.IsAvailable) = (null, false);
        await comparison.Choices.OpenScriptAsync();
        Assert.Equal("A script cannot be written yet for this type of database.", script.State);
        Assert.False(comparison.Choices.CanChoose);
    }

    [Fact]
    public async Task SavedChangesAreNotAskedAgain()
    {
        using var comparison = await CreateWithDifferencesAsync();
        var script = comparison.Choices.Script;
        await comparison.Choices.OpenScriptAsync();
        script.Text = "mine";
        Scripts.Error = new UnauthorizedAccessException();
        Assert.Equal("Access to this file or folder is denied.", await script.SaveAsync("a.sql"));
        Assert.True(script.HasUnsavedChanges);

        Scripts.Error = null;
        Assert.Null(await script.SaveAsync("a.sql"));
        Assert.Equal(("mine", false), (Scripts.Saved, script.HasUnsavedChanges));
        script.Text = "again";
        Assert.True(script.HasUnsavedChanges);
    }

    // A check box cannot be awaited.
    private static async Task WaitAsync(Func<bool> isDone)
    {
        for (var attempt = 0; attempt < 200 && !isDone(); attempt++)
            await Task.Delay(10, TestContext.Current.CancellationToken);
        Assert.True(isDone());
    }

    #endregion

    // Called by the only test that may create the application.
    internal static async Task CheckPageAsync()
    {
        using var comparison = await new ComparisonViewModelTests().CreateWithDifferencesAsync();
        using var page = new ComparisonPage(comparison, new WindowDialogs());
        var window = new Window { Content = page, Width = 800, Height = 600, ShowInTaskbar = false, ShowActivated = false };
        window.Show();
        var (reference, compared, rows) = ((ComboBox)page.FindName("ReferenceBox"), (ComboBox)page.FindName("ComparedBox"), (ListBox)page.FindName("RowList"));

        // The controls keep their selection when their list is replaced.
        async Task CheckAsync()
        {
            await Dispatcher.Yield(DispatcherPriority.Background);
            Assert.Same(comparison.Reference, reference.SelectedItem);
            Assert.Same(comparison.Compared, compared.SelectedItem);
            Assert.Equal((comparison.References.IndexOf(comparison.Reference!), 0), (reference.SelectedIndex, compared.SelectedIndex));
            Assert.Equal(comparison.List.Rows.IndexOf(comparison.List.SelectedRow!), rows.SelectedIndex);
            Assert.NotNull(rows.SelectedItem);
            Assert.Same(comparison.List.SelectedRow, rows.SelectedItem);
        }

        await CheckAsync();
        await comparison.SwapAsync();
        await CheckAsync();
        await comparison.RefreshAsync();
        await CheckAsync();
        await comparison.AnalyzeAsync();
        await CheckAsync();
        ((SearchField)page.FindName("SearchBox")).Text = "orderlist";
        await CheckAsync();
        Assert.Equal("dbo.OrderList", comparison.List.SelectedRow?.Name);

        // The script is beside the details, and what the user types reaches the view model.
        await comparison.Choices.OpenScriptAsync();
        await CheckAsync();
        var (details, panel, editor) = ((Grid)page.FindName("Details"), (Border)page.FindName("ScriptPanel"), (ScriptEditor)page.FindName("ScriptText"));
        window.Width = 480;
        window.UpdateLayout();
        Assert.True(details.ActualWidth > 80 && panel.ActualWidth > 160 && rows.ActualWidth > 130, $"{rows.ActualWidth}, {details.ActualWidth}, {panel.ActualWidth}");
        Assert.True(panel.TranslatePoint(new Point(panel.ActualWidth, 0), page).X <= page.ActualWidth);
        var text = (ICSharpCode.AvalonEdit.TextEditor)editor.FindName("Editor");
        text.Text = "wrong";
        await comparison.Choices.Script.Checking;
        Assert.Equal(("wrong", 1), (comparison.Choices.Script.Text, editor.Errors?.Count));
        ((Button)page.FindName("ShowErrorButton")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert.Equal(2, text.CaretOffset);
        comparison.Choices.Script.Close();
        window.UpdateLayout();
        Assert.Equal((Visibility.Collapsed, 0), (panel.Visibility, panel.ActualWidth));
        window.Close();
    }

    private void Add(string name, string type, bool isAnalyzed)
    {
        Databases.Add(name, type);
        if (isAnalyzed)
            Databases.TableCounts[Databases.Databases.Count] = 1;
    }

    private ComparisonViewModel Create()
    {
        var analysis = new AnalysisService(Structures, Status);
        var databases = new DatabaseListViewModel(Databases, new DisplaySettingsViewModelTests.RepositoryStub().CreateService(), new FeatureCatalog(), TimeProvider.System, analysis);
        return new ComparisonViewModel(Service, databases, analysis, new SyntaxServiceStub(), Migrations, new MigrationScriptViewModel(Scripts, Status), Status);
    }

    private async Task<ComparisonViewModel> CreateWithDifferencesAsync()
    {
        Add("Dev", "one", true);
        Add("Prod", "one", true);
        Service.Result = new DatabaseComparison
        {
            Reference = Empty,
            Compared = Empty,
            Differences =
            [
                CreateDifference("Table", "Areas", DifferenceEnum.OnlyInReference, null, new PropertyDifference { Name = "Field Id", ReferenceValue = "int", State = PropertyStateEnum.Different }),
                CreateDifference("Field", "Id", DifferenceEnum.Different, "Orders",
                    new PropertyDifference { Name = "Type", ReferenceValue = "int", ComparedValue = "bigint", State = PropertyStateEnum.Different },
                    new PropertyDifference { Name = "Default value", IsComparedRead = false, State = PropertyStateEnum.Unknown }),
                CreateDifference("Index", "IX_Orders", DifferenceEnum.OnlyInCompared, "Orders"),
                CreateDifference("View", "OrderList", DifferenceEnum.Different, null,
                    new PropertyDifference { Name = "SQL text", ReferenceValue = "SELECT 1", ComparedValue = "SELECT 2", State = PropertyStateEnum.Different, IsText = true })
            ],
            UnreadParts = [new Difference { Kind = "Analysis", Name = "Triggers", State = DifferenceEnum.NotComparable, Reason = "Not read." }]
        };
        var comparison = Create();
        await comparison.RefreshAsync(1);
        return comparison;
    }

    private static Difference CreateDifference(string kind, string name, DifferenceEnum state, string? table, params IPropertyDifference[] properties) =>
        new() { Kind = kind, GroupName = table is null ? $"{kind}s" : "Tables", SchemaName = "dbo", Name = name, State = state, OwnerKind = table is null ? null : "Table", OwnerName = table, Properties = properties };

    internal class ServiceStub : IDatabaseComparisonService
    {
        public IDatabaseComparison? Result { get; set; } = new DatabaseComparison { Reference = Empty, Compared = Empty };
        public Exception? Error { get; set; }
        public int CallCount { get; set; }

        public bool CanCompare(IDatabase reference, IDatabase compared) =>
            reference.Id != compared.Id && reference.ConnectionSettings?.ContributionId == compared.ConnectionSettings?.ContributionId;

        public Task<IDatabaseComparison?> CompareAsync(IDatabase reference, IDatabase compared)
        {
            CallCount++;
            return Error is null ? Task.FromResult(Result) : throw Error;
        }

        public IList<(string? ReferenceLine, string? ComparedLine, bool IsDifferent)> CompareLines(IPropertyDifference property) =>
            [(property.ReferenceValue, property.ComparedValue, true)];
    }

    private class SyntaxServiceStub : ISqlSyntaxService
    {
        public ISqlSyntax? GetSyntax(IDatabase database) => new SyntaxStub();
    }

    // Understands everything, except one word.
    private class SyntaxStub : ISqlSyntax
    {
        public IList<string> Keywords { get; set; } = ["SELECT"];
        public IList<string> Types { get; set; } = [];
        public IList<string> Functions { get; set; } = [];
        public IList<ISqlSpan> Spans { get; set; } = [];
        public string NameCharacters { get; set; } = "_";
        public string VariablePrefixes { get; set; } = "";

        public IList<ISqlError>? Check(string script) => script == "wrong" ? [new ErrorStub()] : [];

        public string? WriteMigration(IMigration migration) => null;
    }

    private class ErrorStub : ISqlError
    {
        public int Line { get; set; } = 1;
        public int Column { get; set; } = 3;
        public string Message { get; set; } = "Not understood.";
    }

    private class MigrationStub : IMigrationService
    {
        public bool IsAvailable { get; set; } = true;
        public Exception? Error { get; set; }

        public string? WriteScript(IDatabase reference, IDatabase compared, IDatabaseComparison comparison, IList<IDifference> differences) =>
            Error is not null ? throw Error : IsAvailable ? string.Join(',', differences.Select(difference => difference.Name)) : null;
    }

    private class ScriptStorageStub : IScriptStorage
    {
        public string? Saved { get; set; }
        public Exception? Error { get; set; }

        public Task SaveAsync(string path, string script)
        {
            Saved = script;
            return Error is null ? Task.CompletedTask : throw Error;
        }
    }
}
