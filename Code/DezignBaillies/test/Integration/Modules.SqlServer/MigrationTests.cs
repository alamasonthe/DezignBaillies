using System.Text.RegularExpressions;
using DezignBaillies.Application;
using DezignBaillies.Application.Comparison;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;
using Microsoft.Data.SqlClient;
using SqlServer;
using Xunit;

namespace Integration;

/// <summary>The scripts are really run, as a tool of SQL Server does: batch after batch, even after an error.</summary>
[Trait("Nature", "Integration")]
public partial class MigrationTests(TemporaryServer server)
{
    private static string CommitCommand { get; set; } = "COMMIT TRANSACTION;";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WholeScriptLeavesOnlyWhatItAnnounces(bool isModelAnalysisOld)
    {
        var (model, target) = await CreateDatabasesAsync();
        var script = Write(await CompareAsync(model, target, isModelAnalysisOld), null);
        Assert.Empty(new SqlSyntax().Check(script)!);

        Assert.Empty(await RunAsync(target, script));

        var remaining = await CompareAsync(model, target);
        Assert.Equal("""
            Column Customers.OldName: OnlyInCompared
            Index Customers.IX_Gone: OnlyInCompared
            UniqueConstraint Customers.UQ_Old_Email: OnlyInCompared
            CheckConstraint Customers.CK_Old: OnlyInCompared
            Column Details.Id: IsAutoIncrement, Auto-increment start, Auto-increment step
            Table Obsolete: OnlyInCompared
            Table Orders: ColumnOrder
            View CustomerNames: Columns, ViewColumn
            View Kept: OnlyInCompared
            View ObsoleteView: OnlyInCompared
            Procedure Renamed: Definition
            Function IsValid: Definition
            Type Items: OnlyInReference
            Partition function Years: OnlyInReference
            """, string.Join(Environment.NewLine, remaining.Differences.Select(Describe)), ignoreLineEndingDifferences: true);
        Assert.Equal("Ada 10.00 none|Bob 0.00 none|Eve 7.00 none", await ReadAsync(target, "SELECT STRING_AGG(CONCAT(Name, ' ', Balance, ' ', OldName), '|') WITHIN GROUP (ORDER BY Id) FROM dbo.Customers"));
        Assert.Equal("3 3 1", await ReadAsync(target, "SELECT CONCAT((SELECT COUNT(*) FROM sales.Orders), ' ', (SELECT COUNT(*) FROM sales.Lines), ' ', (SELECT COUNT(*) FROM dbo.Obsolete))"));

        // The opposite direction meets other obstacles.
        Assert.Empty(await RunAsync(model, Write(await CompareAsync(target, model), null)));
    }

    [Theory]
    [InlineData("ALTER TABLE dbo.Customers ADD ( wrong;")]
    [InlineData("SELECT * FROM dbo.Missing;")]
    [InlineData("INSERT INTO dbo.Countries (Id, Name) VALUES (1, 'Twice');")]
    public async Task ErrorInTheMiddleChangesNothing(string wrongCommand)
    {
        var (model, target) = await CreateDatabasesAsync();
        var before = await CompareAsync(model, target);
        var script = Write(before, null);
        var position = script.IndexOf("-- Primary key [PK_Orders] of [sales].[Orders]", script.IndexOf("-- KEYS, CONSTRAINTS", StringComparison.Ordinal), StringComparison.Ordinal);

        var errors = await RunAsync(target, script.Insert(position, $"{wrongCommand}\nGO\nIF @@ERROR <> 0 OR @@TRANCOUNT = 0 SET NOEXEC ON;\nGO\n"));

        Assert.NotEmpty(errors);
        Assert.Equal(before.Differences.Select(Describe), (await CompareAsync(model, target)).Differences.Select(Describe));
        Assert.Equal("2", await ReadAsync(target, "SELECT CONCAT(COUNT(*), '') FROM dbo.Countries"));
    }

    // What a choice needs can be absent from it. The script must then tell it instead of failing.
    [Fact]
    public async Task EachDifferenceCanBeChosenAlone()
    {
        var (model, target) = await CreateDatabasesAsync();
        var comparison = await CompareAsync(model, target);
        var errors = new List<string>();
        foreach (var difference in comparison.Differences)
        {
            var script = Write(comparison, [difference]);
            errors.AddRange((await RunAsync(target, script.Replace(CommitCommand, "ROLLBACK TRANSACTION;"))).Select(error => $"{Describe(difference)}: {error}"));
        }

        Assert.Empty(errors);
    }

    private async Task<(string Model, string Target)> CreateDatabasesAsync() =>
        (await server.CreateDatabaseFromAsync("MigrationModel"), await server.CreateDatabaseFromAsync("MigrationTarget"));

    // An analysis saved before still has the parentheses that SQL Server adds.
    private static void AddParentheses(IDatabaseStructure structure)
    {
        foreach (var table in structure.Tables)
        {
            foreach (var column in table.Columns)
            {
                column.ColumnDefault = Add(column.ColumnDefault);
                column.GenerationExpression = Add(column.GenerationExpression);
            }
            foreach (var constraint in table.CheckConstraints)
                constraint.CheckClause = Add(constraint.CheckClause);
            foreach (var index in table.Indexes)
                index.FilterCondition = Add(index.FilterCondition);
        }

        static string? Add(string? text) => text is null || text.StartsWith("CREATE", StringComparison.Ordinal) ? text : $"({text})";
    }

    private async Task<IDatabaseComparison> CompareAsync(string reference, string compared, bool isReferenceOld = false)
    {
        var factory = new EntityFactory();
        var analysis = new DatabaseAnalysis(factory, new TestLogger());
        var structures = new StructureRepositoryStub();
        foreach (var name in new[] { reference, compared })
            structures.Saved.Add(await analysis.GetStructureAsync(server.CreateSettings(name).ToJson()));
        if (isReferenceOld)
            AddParentheses(structures.Saved[0]);
        return (await new DatabaseComparisonService(structures, new SyntaxServiceStub()).CompareAsync(
            factory.CreateDatabase(0, reference, null, null, null), factory.CreateDatabase(1, compared, null, null, null)))!;
    }

    #region Script of one table

    /// <summary>The script of each table creates the same table again. Only the triggers are left out, as the scripts say.</summary>
    [Fact]
    public async Task TableScriptsCreateTheSameTables()
    {
        var (model, target) = (await server.CreateDatabaseFromAsync("MigrationModel"), await server.CreateDatabaseFromAsync("MigrationModel"));
        var structure = await ExtractAsync(model);
        await server.ExecuteAsync(target, """
            ALTER TABLE dbo.Prices SET (SYSTEM_VERSIONING = OFF);
            DROP VIEW dbo.Bound, dbo.Labels;
            DECLARE @sql nvarchar(max) = (SELECT STRING_AGG(CONCAT(N'ALTER TABLE ', QUOTENAME(OBJECT_SCHEMA_NAME(parent_object_id)), '.', QUOTENAME(OBJECT_NAME(parent_object_id)), ' DROP CONSTRAINT ', QUOTENAME(name)), ';') FROM sys.foreign_keys);
            EXEC(@sql);
            SET @sql = (SELECT STRING_AGG(CONCAT(N'DROP TABLE ', QUOTENAME(SCHEMA_NAME(schema_id)), '.', QUOTENAME(name)), ';') FROM sys.tables);
            EXEC(@sql);
            """);

        var syntax = new SqlSyntax();
        var scripts = structure.Tables.Where(table => !table.SpecificDatabaseObjectProperties.Any(property => property.ReplacesName)).Select(table => syntax.WriteTableCreation(table, structure)!).ToList();
        Assert.All(scripts, script => Assert.Empty(syntax.Check(script)!));

        // A table can reference another one that does not exist yet, so its keys wait. They are at the end of its script.
        var batches = scripts.Select(script => BatchEndRegex().Split(script.ReplaceLineEndings("\n"))).ToList();
        var tables = batches.SelectMany(items => items.TakeWhile(batch => !batch.Contains("FOREIGN KEY")));
        var keys = batches.SelectMany(items => items.SkipWhile(batch => !batch.Contains("FOREIGN KEY")));
        Assert.Empty(await RunAsync(target, string.Join("\nGO\n", tables.Concat(keys))));

        var remaining = (await CompareAsync(model, target)).Differences.Select(Describe).ToList();
        Assert.All(remaining.Except(["View Bound: OnlyInReference", "View Labels: OnlyInReference"]), text => Assert.StartsWith("Trigger ", text));
    }

    #endregion

    #region Names chosen by SQL Server

    /// <summary>SQL Server puts the number of the table in the name of its history table, and this number depends on what was created before.</summary>
    [Fact]
    public async Task HistoryTablesWithDifferentGeneratedNamesAreTheSame()
    {
        var (model, target) = (await server.CreateDatabaseFromAsync("MigrationModel"), await server.CreateDatabaseFromAsync("MigrationModel"));
        await server.ExecuteAsync(model, CreateVersionedTable);
        await server.ExecuteAsync(target, $"CREATE TABLE dbo.Before (Id int); DROP TABLE dbo.Before; {CreateVersionedTable}");

        var (reference, compared) = (await ExtractAsync(model), await ExtractAsync(target));
        var (first, second) = (FindHistory(reference), FindHistory(compared));
        Assert.NotEqual(first.Name, second.Name);
        Assert.Empty((await CompareAsync(model, target)).Differences);
    }

    private static string CreateVersionedTable { get; set; } = """
        CREATE TABLE dbo.Versioned (Id int NOT NULL CONSTRAINT PK_Versioned PRIMARY KEY, Price int NOT NULL,
            Started datetime2 GENERATED ALWAYS AS ROW START NOT NULL, Ended datetime2 GENERATED ALWAYS AS ROW END NOT NULL,
            PERIOD FOR SYSTEM_TIME (Started, Ended)) WITH (SYSTEM_VERSIONING = ON)
        """;

    private static ITable FindHistory(IDatabaseStructure structure) =>
        structure.Tables.Single(table => table.SpecificDatabaseObjectProperties.Any(property => property is { ReplacesName: true, Value: "dbo.Versioned" }));

    #endregion

    private Task<IDatabaseStructure> ExtractAsync(string database) =>
        new DatabaseAnalysis(new EntityFactory(), new TestLogger()).GetStructureAsync(server.CreateSettings(database).ToJson());

    private static string Write(IDatabaseComparison comparison, IList<IDatabaseObjectDifference>? differences) => new SqlSyntax().WriteMigration(new DatabaseMigration
    {
        ReferenceName = "Model",
        ComparedName = "Target",
        Comparison = comparison,
        Differences = differences ?? comparison.Differences
    })!;

    private static string Describe(IDatabaseObjectDifference difference)
    {
        var name = difference.OwnerName is null ? difference.Name : $"{difference.OwnerName}.{difference.Name}";
        var properties = difference.Properties.Where(property => property.State == PropertyStateEnum.Different)
            .Select(property => ((property.ReferenceItem ?? property.ComparedItem) as ISpecificDatabaseObjectProperty)?.Name ?? property.Property.ToString());
        return $"{difference.SpecificDatabaseObjectType ?? difference.DatabaseObjectType.ToString()} {name}: {(difference.State == DifferenceEnum.Different ? string.Join(", ", properties) : difference.State)}";
    }

    private async Task<IList<string>> RunAsync(string database, string script)
    {
        await using var connection = await OpenAsync(database);
        var errors = new List<string>();
        foreach (var batch in BatchEndRegex().Split(script.ReplaceLineEndings("\n")).Where(batch => batch.Trim().Length > 0))
        {
            await using var command = connection.CreateCommand();
            command.CommandText = batch;
            try
            {
                await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            }
            catch (SqlException error)
            {
                errors.Add($"{error.Message} In: {batch.Trim()}");
            }
        }
        return errors;
    }

    [GeneratedRegex("^GO$", RegexOptions.Multiline)]
    private static partial Regex BatchEndRegex();

    private async Task<string?> ReadAsync(string database, string query)
    {
        await using var connection = await OpenAsync(database);
        await using var command = connection.CreateCommand();
        command.CommandText = query;
        return (string?)await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
    }

    private async Task<SqlConnection> OpenAsync(string database)
    {
        var connection = new SqlConnection(ConnectionStringFactory.Create(new ConnectionSettings { Server = server.Server, TrustServerCertificate = true }, database));
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        return connection;
    }

    /// <summary>The comparison only reads the structures. The identifier of a database is its position.</summary>
    private class StructureRepositoryStub : IDatabaseStructureRepository
    {
        public IList<IDatabaseStructure> Saved { get; set; } = [];

        public Task<IDatabaseStructure?> GetAsync(int databaseId) => Task.FromResult<IDatabaseStructure?>(Saved[databaseId]);
        public Task SaveAsync(IDatabase database, IDatabaseStructure structure, DateTimeOffset analyzedAt, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IDictionary<int, int>> GetTableCountsAsync() => throw new NotSupportedException();
    }

    private class SyntaxServiceStub : ISqlSyntaxService
    {
        public ISqlSyntax? GetSyntax(IDatabase database) => new SqlSyntax();
    }
}
