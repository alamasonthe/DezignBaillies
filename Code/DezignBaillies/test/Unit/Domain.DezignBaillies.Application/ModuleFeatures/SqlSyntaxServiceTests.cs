using DezignBaillies.Application;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.ModuleFeatures;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Databases;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class SqlSyntaxServiceTests
{
    private ContributionCatalog Catalog { get; set; } = new();
    private SqlSyntaxService Service { get; set; }

    public SqlSyntaxServiceTests()
    {
        Service = new SqlSyntaxService(Catalog);
    }

    [Fact]
    public void FirstSyntaxOfTheDialectIsUsed()
    {
        Add(Catalog.DatabaseAnalyses, new TestDatabaseAnalysis(), "analysis", "tsql");
        Add(Catalog.SqlSyntaxes, new TestSqlSyntax(), "A", "sqlite");
        Add(Catalog.SqlSyntaxes, new TestSqlSyntax(), "C", "tsql");
        var expected = Add(Catalog.SqlSyntaxes, new TestSqlSyntax(), "B", "tsql");

        Assert.Same(expected, Service.GetSyntax(CreateDatabase("analysis")));
    }

    [Fact]
    public void SyntaxIsOptional()
    {
        Add(Catalog.SqlSyntaxes, new TestSqlSyntax(), "syntax", "sqlite");
        Add(Catalog.DatabaseAnalyses, new TestDatabaseAnalysis(), "without dialect", null);
        Add(Catalog.DatabaseAnalyses, new TestDatabaseAnalysis(), "without syntax", "tsql");

        Assert.Null(Service.GetSyntax(CreateDatabase("without dialect")));
        Assert.Null(Service.GetSyntax(CreateDatabase("without syntax")));
        Assert.Null(Service.GetSyntax(CreateDatabase("missing module")));

        // The settings of another Windows account cannot be read.
        Assert.Null(Service.GetSyntax(CreateDatabase(null)));
    }

    private static T Add<T>(IDictionary<string, IContributionCatalogEntry<T>> entries, T instance, string id, string? dialect)
    {
        entries.Add(id, new ContributionCatalogEntry<T>
        {
            Module = new TestModule(),
            Contribution = new TestContribution { Id = id, Label = id, SqlDialect = dialect },
            Instance = instance
        });
        return instance;
    }

    private static IDatabase CreateDatabase(string? contributionId)
    {
        var factory = new EntityFactory();
        return factory.CreateDatabase(1, "Sales", null, contributionId is null ? null : factory.CreateConnectionSettings(contributionId, "{}"), null);
    }
}
