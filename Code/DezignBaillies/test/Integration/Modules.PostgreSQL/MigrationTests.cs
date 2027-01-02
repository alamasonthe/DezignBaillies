using System.Text.RegularExpressions;
using DezignBaillies.Application;
using DezignBaillies.Application.Comparison;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;
using Npgsql;
using PostgreSQL;
using Xunit;

namespace Integration;

/// <summary>The scripts are really run with psql, which can stop at the first error or continue.</summary>
[Trait("Nature", "Integration")]
[Collection("PostgreSQL server")]
public class MigrationTests(TemporaryServer server) : IAsyncDisposable
{
    public async ValueTask DisposeAsync()
    {
        await server.DeleteAddedDatabasesAsync();
        GC.SuppressFinalize(this);
    }

    private static string Success { get; set; } = "The whole script was run.";

    #region Whole script

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task WholeScriptLeavesOnlyWhatItAnnounces(bool isOpposite, bool isModelAnalysisOld)
    {
        var (model, target) = await CreateDatabasesAsync(isOpposite);
        var before = await ReadRowsAsync(target);

        var script = Write(await CompareAsync(model, target, isModelAnalysisOld));
        CheckSuccess(await server.RunSqlAsync(target, script, false));

        var remaining = (await CompareAsync(model, target)).Differences;
        Assert.Equal(isOpposite ? RemainingOpposite : Remaining, string.Join('\n', remaining.Where(difference => difference.State != DifferenceEnum.OnlyInCompared).Select(Describe)), ignoreLineEndingDifferences: true);
        Assert.Equal(before, await ReadRowsAsync(target));

        // What the model does not have is only proposed.
        Assert.All(remaining.Where(difference => difference.State == DifferenceEnum.OnlyInCompared), difference => Assert.Contains("DELETIONS", script));
    }

    // "twice" has one version in the model and two here, so the analysis does not give it the same name.
    private static string Remaining { get; set; } = """
        Table children: ColumnOrder
        Table customers: ColumnOrder
        Column customers.best_state: OnlyInReference
        Table orders: ColumnOrder
        Function twice: OnlyInReference
        Type mood: Values
        """;

    private static string RemainingOpposite { get; set; } = """
        Table customers: ColumnOrder
        Column customers.state: DataType, ColumnDefault
        Table orders: ColumnOrder
        Type mood: Values
        Type place: Attributes
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeletionsWorkWhenTheirCommentMarksAreRemoved(bool isOpposite)
    {
        var (model, target) = await CreateDatabasesAsync(isOpposite);
        var script = Write(await CompareAsync(model, target));
        var start = script.IndexOf("-- DELETIONS", StringComparison.Ordinal);
        script = script[..start] + Regex.Replace(script[start..], "^-- (?=DROP |ALTER )", "", RegexOptions.Multiline);

        CheckSuccess(await server.RunSqlAsync(target, script, false));

        Assert.DoesNotContain((await CompareAsync(model, target)).Differences, difference => difference.State == DifferenceEnum.OnlyInCompared);
    }

    #endregion

    #region One difference

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EachDifferenceAloneIsDoneOrHasAReason(bool isOpposite)
    {
        var (model, target) = await CreateDatabasesAsync(isOpposite);
        var comparison = await CompareAsync(model, target);
        var scripts = comparison.Differences.Select(difference => (Name: Describe(difference), IsRemoved: difference.State == DifferenceEnum.OnlyInCompared, Text: Write(comparison, difference).ReplaceLineEndings("\n"))).ToList();

        // Without COMMIT, all the scripts run on the same database, with only one client. The names go to the output of the errors.
        var output = await server.RunSqlAsync(target, string.Concat(scripts.Select((script, index) => $"\\warn SCRIPT {index}.\n{script.Text.Replace("\nCOMMIT;\n", "\nROLLBACK;\n")}\n")), false);

        var failures = new List<string>();
        for (var index = 0; index < scripts.Count; index++)
        {
            var (name, isRemoved, text) = scripts[index];
            var result = output[output.IndexOf($"SCRIPT {index}.", StringComparison.Ordinal)..].Split("SCRIPT ")[1];
            var commands = text[text.IndexOf("check_function_bodies = off;", StringComparison.Ordinal)..text.IndexOf("-- END:", StringComparison.Ordinal)].Split('\n').Skip(1);
            if (GetErrors(result) is { Length: > 0 } errors)
                failures.Add($"{name}: {errors}");
            else if (!commands.Any(line => line.Trim().Length > 0 && !line.StartsWith("--")) && !text.Contains("NOT DONE") && !(isRemoved && text.Contains("DELETIONS")))
                failures.Add($"{name}: neither done nor explained");
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    #endregion

    #region Errors

    [Fact]
    public async Task ErrorAtAnyCommandChangesNothing()
    {
        var (model, target) = await CreateDatabasesAsync();
        var original = await server.CopyDatabaseAsync(target);
        var before = await ReadRowsAsync(target);
        var script = Write(await CompareAsync(model, target)).ReplaceLineEndings("\n");
        var scripts = Regex.Matches(script, "(?<=\n\n)(?=-- [^=])").Select(match => match.Index).Where(index => index > script.IndexOf("\nBEGIN;", StringComparison.Ordinal))
            .Select(index => script.Insert(index, "SELECT 1 / 0;\n")).ToList();
        Assert.True(scripts.Count > 100);

        // This client continues after an error.
        var output = await server.RunSqlAsync(target, string.Join('\n', scripts), false);
        Assert.DoesNotContain(Success, output);
        Assert.Equal(scripts.Count, Regex.Count(output, "Nothing was changed\\."));

        // This one stops, and its connection is closed.
        foreach (var stopped in new[] { scripts[0], scripts[scripts.Count / 2], scripts[^1] })
            Assert.DoesNotContain(Success, await server.RunSqlAsync(target, stopped, true));

        Assert.Empty((await CompareAsync(original, target)).Differences);
        Assert.Equal(before, await ReadRowsAsync(target));
    }

    [Fact]
    public async Task ErrorInATransactionThatIsAlreadyOpenCancelsEverything()
    {
        var (model, target) = await CreateDatabasesAsync();
        var original = await server.CopyDatabaseAsync(target);
        var script = Write(await CompareAsync(model, target));

        var output = await server.RunSqlAsync(target, $"BEGIN;\nCREATE TABLE before_script (id integer);\n{script.Replace("SET CONSTRAINTS ALL IMMEDIATE;", "SELECT 1 / 0;")}", false);

        Assert.Contains("Nothing was changed.", output);
        Assert.Empty((await CompareAsync(original, target)).Differences);
    }

    // The present rows decide, not the script.
    [Fact]
    public async Task RowThatDoesNotFitChangesNothing()
    {
        var (model, target) = await CreateDatabasesAsync();
        await server.ExecuteAsync(target, "UPDATE public.customers SET required = NULL WHERE id = 1");
        var original = await server.CopyDatabaseAsync(target);

        var output = await server.RunSqlAsync(target, Write(await CompareAsync(model, target)), false);

        Assert.Contains("contains null values", output);
        Assert.Contains("Nothing was changed.", output);
        Assert.Empty((await CompareAsync(original, target)).Differences);
    }

    #endregion

    #region Rows

    [Fact]
    public async Task NumbersContinueAfterThePresentOnes()
    {
        var (model, target) = await CreateDatabasesAsync();
        CheckSuccess(await server.RunSqlAsync(target, Write(await CompareAsync(model, target)), true));

        await server.ExecuteAsync(target, """
            INSERT INTO public.customers (name, required) VALUES ('New', 1);
            INSERT INTO public.plain_numbers DEFAULT VALUES;
            INSERT INTO sales.orders (customer_id) VALUES (1);
            """);

        // The last number of the sequence was 41, and its step is now 10. The new column used four numbers: three present rows and the new one.

        Assert.Equal("91 / 8 61 71 / 8 / 91", await ReadAsync(target, """
            SELECT concat_ws(' / ', (SELECT max(id) FROM public.customers), (SELECT concat_ws(' ', max(id), max(other_id), max(third_id)) FROM public.plain_numbers),
                (SELECT max(id) FROM sales.orders), nextval('public.numbers'))
            """));
    }

    #endregion

    #region Script of one table

    /// <summary>The script of each table creates the same table again. Only the triggers, the rules and the policies are left out, as the scripts say.</summary>
    [Fact]
    public async Task TableScriptsCreateTheSameTables()
    {
        var (model, target) = (await server.CreateDatabaseFromAsync("MigrationModel"), await server.CreateDatabaseFromAsync("MigrationModel"));
        var structure = await new DatabaseAnalysis(new EntityFactory(), new TestLogger()).GetStructureAsync(server.CreateSettings(model).ToJson());
        var tables = structure.Tables.ToList();
        var names = string.Join(", ", tables.Select(table => $"\"{table.SchemaName}\".\"{table.Name.Replace("\"", "\"\"")}\""));
        await server.ExecuteAsync(target, $"DROP TABLE {names} CASCADE");

        // A table can need another one that does not exist yet, so the partitions wait, then the keys.
        var lines = tables.OrderBy(table => table.SpecificDatabaseObjectProperties.Any(property => property.Name is "Inherits from" or "Partition of"))
            .SelectMany(table => new SqlSyntax().WriteTableCreation(table, structure)!.ReplaceLineEndings("\n").Split('\n')).ToList();
        var output = await server.RunSqlAsync(target, string.Join('\n', lines.Where(line => !line.Contains(" FOREIGN KEY ")).Concat(lines.Where(line => line.Contains(" FOREIGN KEY ")))), false);
        Assert.Equal("", GetErrors(output));

        var remaining = (await CompareAsync(model, target)).Differences.Where(difference => difference.DatabaseObjectType is not (DatabaseObjectTypeEnum.View or DatabaseObjectTypeEnum.Function or DatabaseObjectTypeEnum.Procedure)).Select(Describe);
        Assert.All(remaining, text => Assert.Matches("^(Trigger|Rule|Row security policy) .*: OnlyInReference$", text));
    }

    #endregion

    #region Tools

    // Each message starts with the path of the file.
    private static string GetErrors(string output) => string.Join('\n', output.ReplaceLineEndings("\n").Split('\n').Where(line => line.Contains("ERROR:")).Select(line => line[line.IndexOf("ERROR:", StringComparison.Ordinal)..]).Take(3));

    private static void CheckSuccess(string output)
    {
        Assert.Equal("", GetErrors(output));
        Assert.Contains(Success, output);
    }

    private Task<string> ReadRowsAsync(string database) => ReadAsync(database, """
        SELECT concat_ws(' / ', (SELECT string_agg(concat_ws(' ', id, name, amount), ',' ORDER BY id) FROM public.customers), (SELECT count(*) FROM sales.orders),
            (SELECT count(*) FROM sales.lines), (SELECT string_agg(concat_ws(' ', id, other_id, third_id), ',' ORDER BY id) FROM public.plain_numbers), (SELECT count(*) FROM public.events), (SELECT count(*) FROM public.parents))
        """);

    private async Task<(string Model, string Target)> CreateDatabasesAsync(bool isOpposite = false)
    {
        var (model, target) = (await server.CreateDatabaseFromAsync("MigrationModel"), await server.CreateDatabaseFromAsync("MigrationTarget"));
        return isOpposite ? (target, model) : (model, target);
    }

    // An analysis saved before still has the parentheses that PostgreSQL adds to the operations. The defaults of the model are values and functions, without any.
    private static void AddParentheses(IDatabaseStructure structure)
    {
        foreach (var table in structure.Tables)
        {
            foreach (var column in table.Columns)
                column.GenerationExpression = Add(column.GenerationExpression);
            foreach (var constraint in table.CheckConstraints)
                constraint.CheckClause = Add(constraint.CheckClause);
            foreach (var index in table.Indexes)
                index.FilterCondition = Add(index.FilterCondition);
        }

        static string? Add(string? text) => text is null ? text : $"({text})";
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

    private static string Write(IDatabaseComparison comparison, params IList<IDatabaseObjectDifference> differences) => new SqlSyntax().WriteMigration(new DatabaseMigration
    {
        ReferenceName = "Model",
        ComparedName = "Target",
        Comparison = comparison,
        Differences = differences.Count == 0 ? comparison.Differences : differences
    })!;

    private static string Describe(IDatabaseObjectDifference difference)
    {
        var name = difference.OwnerName is null ? difference.Name : $"{difference.OwnerName}.{difference.Name}";
        var properties = difference.Properties.Where(property => property.State == PropertyStateEnum.Different)
            .Select(property => ((property.ReferenceItem ?? property.ComparedItem) as ISpecificDatabaseObjectProperty)?.Name ?? property.Property.ToString());
        return $"{difference.SpecificDatabaseObjectType ?? difference.DatabaseObjectType.ToString()} {name}: {(difference.State == DifferenceEnum.Different ? string.Join(", ", properties) : difference.State)}";
    }

    private async Task<string> ReadAsync(string database, string query)
    {
        var settings = server.CreateSettings(database);
        await using var connection = new NpgsqlConnection($"{ConnectionStringFactory.Create(settings, database)};Pooling=false");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = query;
        return (string)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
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

    #endregion
}
