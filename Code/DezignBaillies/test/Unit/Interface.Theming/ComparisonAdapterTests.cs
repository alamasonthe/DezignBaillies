using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DezignBaillies.Adapters;
using DezignBaillies.Application;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Comparison;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures.SqlSyntax;
using DezignBaillies.Views.Controls;
using DezignBaillies.Views.PageHost;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ComparisonAdapterTests
{
    private ServiceStub Service { get; set; } = new();
    private DatabasesAdapterTests.DatabasesStub Databases { get; set; } = new();
    private AnalysisAdapterTests.StructuresStub Structures { get; set; } =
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
        Assert.False(comparison.HasResult);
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
            comparison.Rows.Select(row => $"{row.Level} {row.Kind} {row.Name}{row.CountText} {row.Result}"));
        Assert.Equal(["Only in Dev (1)", "Only in Prod (1)", "Different (2)", "Cannot be compared (0)"], comparison.Filters.Select(filter => filter.Text));
        Assert.Equal(("4 differences", "Some parts could not be compared: see the end of the list."), (comparison.Summary, comparison.Notice));
        Assert.Equal("Table dbo.Areas, Only in Dev", comparison.Rows[1].Description);

        // The first difference is already shown.
        Assert.Same(comparison.Rows[1], comparison.SelectedRow);
        Assert.Equal("It exists in \"Dev\", but not in \"Prod\".", comparison.Explanation);
        Assert.Equal(("int", ""), (comparison.Properties[0].ReferenceText, comparison.Properties[0].ComparedText));
    }

    [Fact]
    public async Task SearchAndFiltersKeepTheHeadingsAndTheSelection()
    {
        using var comparison = await CreateWithDifferencesAsync();
        comparison.Expand(comparison.Rows.Single(row => row.Name == "dbo.Orders"), true);
        var selected = comparison.Rows.Single(row => row.Name == "IX_Orders");
        comparison.SelectedRow = selected;

        // The words may be in the table and in its part.
        comparison.Search = "orders index";
        Assert.Equal(["Tables", "dbo.Orders", "IX_Orders"], comparison.Rows.Select(row => row.Name));
        Assert.Same(selected.Difference, comparison.SelectedRow?.Difference);

        comparison.Search = "";
        comparison.Filters.Single(filter => filter.State == DifferenceEnum.Different).IsShown = false;
        Assert.Equal(["Tables", "dbo.Areas", "dbo.Orders", "IX_Orders", "Not completely read", "Triggers"], comparison.Rows.Select(row => row.Name));

        Assert.Equal(("2 of 4 differences", "Filter (2 hidden)"), (comparison.Summary, comparison.FilterText));

        comparison.Search = "nothing";
        Assert.Equal("No differences match your search and your choices.", comparison.Message);
        Assert.False(comparison.HasSelection);
    }

    [Fact]
    public async Task SectionsAndObjectsHideAndShowWhatIsBelow()
    {
        using var comparison = await CreateWithDifferencesAsync();
        string[] Names() => [.. comparison.Rows.Select(row => row.Name)];
        void Expand(string name, bool isExpanded) => comparison.Expand(comparison.Rows.Single(row => row.Name == name), isExpanded);

        Expand("dbo.Orders", true);
        Assert.Equal(["Tables", "dbo.Areas", "dbo.Orders", "Id", "IX_Orders", "Views"], Names().Take(6));
        Assert.Equal(("dbo.Orders", "Table dbo.Orders", false), (comparison.SelectedRow?.Name, comparison.Title, comparison.HasDetails));
        Assert.StartsWith("It exists in both databases, but these parts are not the same.", comparison.Explanation);
        Assert.Equal("Table dbo.Orders, 2 differences, expanded", comparison.SelectedRow?.Description);

        Expand("Tables", false);
        Assert.Equal(["Tables", "Views", "dbo.OrderList"], Names().Take(3));
        Assert.Equal(("Tables", "Tables, 3 differences, collapsed"), (comparison.Title, comparison.SelectedRow?.Description));

        // A search shows what it finds, and the list is the same again after it.
        comparison.Search = "index";
        Assert.Equal(["Tables", "dbo.Orders", "IX_Orders"], Names());
        Expand("dbo.Orders", false);
        Assert.Equal(["Tables", "dbo.Orders"], Names());
        comparison.Search = "";
        Assert.Equal(["Tables", "Views", "dbo.OrderList"], Names().Take(3));
        Expand("Tables", true);
        Assert.Contains("IX_Orders", Names());
    }

    [Fact]
    public async Task AllTheNumbersCountTheSameDifferences()
    {
        using var comparison = await CreateWithDifferencesAsync();
        static int Read(ComparisonRowAdapter row) => row.Count ?? 1;

        foreach (var search in new[] { "", "orders", "index", "dbo", "nothing" })
        {
            comparison.Search = search;
            for (var choice = 0; choice < 1 << comparison.Filters.Count; choice++)
            {
                for (var index = 0; index < comparison.Filters.Count; index++)
                    comparison.Filters[index].IsShown = (choice & (1 << index)) != 0;

                var rows = comparison.Rows.TakeWhile(row => row.Name != "Not completely read").ToList();
                var expected = comparison.Filters.Where(filter => filter.IsShown).Sum(filter => filter.Count);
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

        Assert.Equal(["Only in EntityFram…seDevelopment (0)", "Only in EntityFram…useProduction (0)"], comparison.Filters.Take(2).Select(filter => filter.ShortText));
        Assert.Equal("Only in EntityFrameworkWarehouseProduction (0)", comparison.Filters[1].Text);
        Assert.All(comparison.Filters, filter => Assert.False(filter.IsUseful));
    }

    [Fact]
    public async Task ValuesTellWhatIsMissingAndWhatWasNotRead()
    {
        using var comparison = await CreateWithDifferencesAsync();
        comparison.SelectedRow = comparison.Rows.Single(row => row.Name == "dbo.Orders");
        Assert.Equal(["Id", "IX_Orders"], comparison.Parts.Select(part => part.Name));
        comparison.OpenPart(comparison.Parts[0]);
        Assert.Equal(("Id", true), (comparison.SelectedRow?.Name, comparison.Rows.Contains(comparison.SelectedRow!)));

        Assert.Equal("Field Id of dbo.Orders", comparison.Title);
        Assert.Equal(["Type: int > bigint, True", "Default value: None > Not read, False"],
            comparison.Properties.Select(property => $"{property.Name}: {property.ReferenceText} > {property.ComparedText}, {property.IsDifferent}"));
        Assert.Null(comparison.Lines);

        // The text is shown line by line instead.
        comparison.SelectedRow = comparison.Rows.Single(row => row.Name == "dbo.OrderList");
        Assert.Empty(comparison.Properties);
        Assert.Equal([("SELECT 1", "SELECT 2", true)], comparison.Lines);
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
        Assert.True(comparison.HasResult);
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
        Assert.Equal((true, "4 differences", ""), (comparison.HasResult, comparison.Summary, comparison.Notice));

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
        Assert.False(comparison.HasResult);
    }

    // Called by the only test that may create the application.
    internal static async Task CheckPageAsync()
    {
        using var comparison = await new ComparisonAdapterTests().CreateWithDifferencesAsync();
        using var page = new ComparisonPage(comparison);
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
            Assert.Equal(comparison.Rows.IndexOf(comparison.SelectedRow!), rows.SelectedIndex);
            Assert.NotNull(rows.SelectedItem);
            Assert.Same(comparison.SelectedRow, rows.SelectedItem);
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
        Assert.Equal("dbo.OrderList", comparison.SelectedRow?.Name);
        window.Close();
    }

    private void Add(string name, string type, bool isAnalyzed)
    {
        Databases.Add(name, type);
        if (isAnalyzed)
            Databases.TableCounts[Databases.Databases.Count] = 1;
    }

    private ComparisonAdapter Create() => new(Service, new DatabasesAdapter(Databases, Databases, new DisplaySettingsAdapterTests.RepositoryStub().CreateService(), new FeatureCatalog(), TimeProvider.System),
        new AnalysisAdapter(Structures), new SyntaxServiceStub());

    private async Task<ComparisonAdapter> CreateWithDifferencesAsync()
    {
        Add("Dev", "one", true);
        Add("Prod", "one", true);
        Service.Result = new DatabaseComparison
        {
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
        public IDatabaseComparison? Result { get; set; } = new DatabaseComparison();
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
        public ISqlSyntax? GetSyntax(IDatabase database) => null;
    }
}
