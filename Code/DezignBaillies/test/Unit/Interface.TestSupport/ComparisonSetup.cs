using System.Text;
using DezignBaillies.Application;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Comparison;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Sql;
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
        var databases = new DatabaseListViewModel(Databases, Structures, new DisplayModelRepositoryStub().CreateService(), new FeatureCatalog(), TimeProvider.System, analysis, new LoggerStub());
        return new ComparisonViewModel(Service, databases, analysis, new SyntaxServiceStub(), Migrations, new MigrationScriptViewModel(Scripts, Status), Status);
    }

    public async Task<ComparisonViewModel> CreateWithDifferencesAsync()
    {
        Add("Dev", "one", true);
        Add("Prod", "one", true);
        var factory = new EntityFactory();
        var areas = CreateDifference(DatabaseObjectTypeEnum.Table, "Areas", DifferenceEnum.OnlyInReference);
        areas.Parts.Add(CreateDifference(DatabaseObjectTypeEnum.Column, "Id", DifferenceEnum.OnlyInReference, "Areas", factory.CreateColumn("Id", "int", false)));
        Service.Result = new DatabaseComparison
        {
            Reference = new DatabaseStructure(),
            Compared = new DatabaseStructure(),
            Differences =
            [
                areas,
                CreateDifference(DatabaseObjectTypeEnum.Column, "Id", DifferenceEnum.Different, "Orders",
                    factory.CreateColumn("Id", "int", false), factory.CreateColumn("Id", "bigint", false),
                    new PropertyDifference { Property = ComparedPropertyEnum.DataType, State = PropertyStateEnum.Different },
                    new PropertyDifference { Property = ComparedPropertyEnum.ColumnDefault, IsComparedRead = false, State = PropertyStateEnum.Unknown }),
                CreateDifference(DatabaseObjectTypeEnum.Index, "IX_Orders", DifferenceEnum.OnlyInCompared, "Orders"),
                CreateDifference(DatabaseObjectTypeEnum.View, "OrderList", DifferenceEnum.Different, null,
                    factory.CreateView("dbo", "OrderList", [], "SELECT 1"), factory.CreateView("dbo", "OrderList", [], "SELECT 2"),
                    new PropertyDifference { Property = ComparedPropertyEnum.Definition, State = PropertyStateEnum.Different })
            ],
            UnreadParts =
            [
                new UnreadPart
                {
                    Part = StructureKindEnum.Triggers,
                    Reference = factory.CreateStructureReading(ReadingStateEnum.Complete, null),
                    Compared = factory.CreateStructureReading(ReadingStateEnum.NotRead, "No right.")
                }
            ]
        };
        var comparison = Create();
        await comparison.RefreshAsync(1);
        return comparison;
    }

    private static DatabaseObjectDifference CreateDifference(DatabaseObjectTypeEnum type, string name, DifferenceEnum state, string? table = null, object? reference = null, object? compared = null, params IPropertyDifference[] properties) => new()
    {
        DatabaseObjectType = type,
        SchemaName = "dbo",
        Name = name,
        State = state,
        OwnerType = table is null ? null : DatabaseObjectTypeEnum.Table,
        OwnerName = table,
        ReferenceObject = reference,
        ComparedObject = compared,
        Properties = properties
    };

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

        public string? WriteMigration(IDatabaseMigration migration) => null;
        public string? WriteTableCreation(ITable table, IDatabaseStructure structure) => null;
        public string? WriteFirstRowsQuery(string? schemaName, string name, int rowCount) => null;
    }

    private class ErrorStub : ISqlError
    {
        public int Line { get; set; } = 1;
        public int Column { get; set; } = 3;
        public string Message { get; set; } = "Not understood.";
    }
}
