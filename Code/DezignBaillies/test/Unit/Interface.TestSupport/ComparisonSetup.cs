using System.Text;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Comparison;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Comparison;
using DezignBaillies.ViewModels.Databases;

namespace TestSupport;

/// <summary>A comparison of two databases without any real one. The tests change its parts, then look at the view model or at its page.</summary>
public class ComparisonSetup
{
    public DatabaseComparisonServiceStub Service { get; set; } = new();
    public DatabaseServiceStub Databases { get; set; } = new();
    public MigrationServiceStub Migrations { get; set; } = new();
    public StatusService Status { get; set; } = new();
    public TextFileStorageStub Scripts { get; set; } = new();
    public DatabaseStructureServiceStub Structures { get; set; } = new() { Analysis = () => Task.FromResult<IDatabaseStructure>(new DatabaseStructure()) };

    public void Add(string name, string type, bool isAnalyzed)
    {
        Databases.Add(name, type);
        if (isAnalyzed)
            Structures.TableCounts[Databases.Databases.Count] = 1;
    }

    public ComparisonViewModel Create()
    {
        var analysis = new AnalysisService(Structures, Status);
        var databases = new DatabaseListViewModel(Databases, Structures, new DisplayModelStorageStub().CreateService(), new FeatureCatalog(), TimeProvider.System, analysis, new LoggerStub());
        return new ComparisonViewModel(Service, databases, analysis, new SyntaxServiceStub(), Migrations, new MigrationScriptViewModel(Scripts, Status), Status);
    }

    public async Task<ComparisonViewModel> CreateWithDifferencesAsync()
    {
        Add("Dev", "one", true);
        Add("Prod", "one", true);
        Service.Result = new DatabaseComparison
        {
            Reference = new DatabaseStructure(),
            Compared = new DatabaseStructure(),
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
        public Encoding ScriptEncoding { get; set; } = new UTF8Encoding(false);
        public string VariablePrefixes { get; set; } = "";

        public IList<ISqlError>? Check(string script) => script == "wrong" ? [new ErrorStub()] : [];

        public string? WriteMigration(IMigration migration) => null;
        public string? WriteTableCreation(ITable table, IDatabaseStructure structure) => null;
        public string? WriteFirstRowsQuery(string schemaName, string name, int rowCount) => null;
    }

    private class ErrorStub : ISqlError
    {
        public int Line { get; set; } = 1;
        public int Column { get; set; } = 3;
        public string Message { get; set; } = "Not understood.";
    }
}
