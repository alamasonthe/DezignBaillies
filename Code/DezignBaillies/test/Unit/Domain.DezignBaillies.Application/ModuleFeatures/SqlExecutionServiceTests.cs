using DezignBaillies.Application;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.ModuleFeatures;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Modules;
using DezignBaillies.Contracts.Sql;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class SqlExecutionServiceTests
{
    private ContributionCatalog Catalog { get; set; } = new();
    private TestLogger Logger { get; set; } = new();
    private SqlExecutionService Service { get; set; }

    public SqlExecutionServiceTests()
    {
        Service = new SqlExecutionService(Catalog, new SqlSyntaxService(Catalog), Logger);
    }

    [Fact]
    public async Task ModuleOfTheConnectionRunsTheQueryOfItsDialect()
    {
        // Another module knows the same dialect, but not these connection settings.
        Add(Catalog.SqlExecutions, new ExecutionStub { Name = "other" }, "A", new TestModule());
        AddModule(new ExecutionStub { Name = "own" });

        var (result, error) = await Service.ReadFirstRowsAsync(CreateDatabase("secret"), "dbo", "Orders", TestContext.Current.CancellationToken);

        Assert.Null(error);
        Assert.Equal("own|secret|100 dbo.Orders|1000|30", Assert.Single(result!.ColumnNames));
    }

    [Fact]
    public async Task MissingModuleOrConnectionIsSaidSimply()
    {
        var noModule = "The modules that are loaded cannot read the data of this type of database.";
        Assert.Equal(noModule, await GetErrorAsync("{}"));
        Assert.Contains("Edit the connection", await GetErrorAsync(null));

        // An execution without syntax cannot have a query.
        AddModule(new ExecutionStub());
        Catalog.SqlSyntaxes.Clear();
        Assert.Equal(noModule, await GetErrorAsync("{}"));
        Assert.Empty(Logger.Lines);
    }

    [Fact]
    public async Task FailureNeverPutsAValueInTheLog()
    {
        var execution = new ExecutionStub { Error = new InvalidOperationException("The server cannot be reached.", new FormatException("private value")) };
        AddModule(execution);
        Assert.Equal("The server cannot be reached.", await GetErrorAsync("secret"));

        execution.Error = new FormatException("private value");
        Assert.Equal("The data could not be read. The details are in the log file of the application.", await GetErrorAsync("secret"));
        Assert.Equal(2, Logger.Lines.Count);
        Assert.All(Logger.Lines, line => Assert.Contains("FormatException", line));
        Assert.DoesNotContain("private value", string.Join('\n', Logger.Lines));
        Assert.DoesNotContain("secret", string.Join('\n', Logger.Lines));

        execution.Error = new TimeoutException();
        Assert.Contains("more than 30 seconds", await GetErrorAsync("secret"));
    }

    [Fact]
    public async Task CancellationIsNotAFailure()
    {
        AddModule(new ExecutionStub { Error = new InvalidOperationException("Closed.") });
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service.ReadFirstRowsAsync(CreateDatabase("{}"), "dbo", "Orders", source.Token));
        Assert.Empty(Logger.Lines);
    }

    private async Task<string?> GetErrorAsync(string? json)
    {
        var (result, error) = await Service.ReadFirstRowsAsync(CreateDatabase(json), "dbo", "Orders", TestContext.Current.CancellationToken);
        Assert.Null(result);
        return error;
    }

    private void AddModule(ExecutionStub execution)
    {
        var module = new TestModule();
        Add(Catalog.DatabaseAnalyses, new TestDatabaseAnalysis(), "analysis", module);
        Add<ISqlSyntax>(Catalog.SqlSyntaxes, new TestSqlSyntax(), "syntax", module);
        Add<ISqlExecution>(Catalog.SqlExecutions, execution, "execution", module);
    }

    private static void Add<T>(IDictionary<string, IContributionCatalogEntry<T>> entries, T instance, string id, IModule module) =>
        entries.Add(id, new ContributionCatalogEntry<T> { Module = module, Contribution = new TestContribution { Id = id, SqlDialect = "tsql" }, Instance = instance });

    private static IDatabase CreateDatabase(string? json)
    {
        var factory = new EntityFactory();
        return factory.CreateDatabase(1, "Sales", null, factory.CreateConnectionSettings("analysis", json), null);
    }

    private class ExecutionStub : ISqlExecution
    {
        public string Name { get; set; } = "";
        public Exception? Error { get; set; }

        public Task<IResultSet> ReadAsync(string connectionSettingsJson, string query, int maximumTextLength, TimeSpan maximumDuration, CancellationToken cancellationToken) =>
            Error is null ? Task.FromResult(new EntityFactory().CreateResultSet([$"{Name}|{connectionSettingsJson}|{query}|{maximumTextLength}|{maximumDuration.TotalSeconds}"], [])) : throw Error;
    }
}
