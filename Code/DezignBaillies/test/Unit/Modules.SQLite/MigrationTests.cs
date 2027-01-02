using System.IO;
using DezignBaillies.Application;
using DezignBaillies.Application.Comparison;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;
using Microsoft.Data.Sqlite;
using SQLite;
using SQLitePCL;
using Xunit;

namespace Unit;

/// <summary>The scripts are really run on temporary files, by a tool that stops at the first error and by one that continues, as the shell of SQLite does.</summary>
[Trait("Nature", "Unit")]
public class MigrationTests : IDisposable
{
    private string Folder { get; set; } = Directory.CreateTempSubdirectory("DezignBaillies").FullName;

    public void Dispose()
    {
        Directory.Delete(Folder, true);
        GC.SuppressFinalize(this);
    }

    #region Whole script

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WholeScriptLeavesOnlyTheDeletions(bool isContinuing)
    {
        var (model, target) = CreateDatabases();

        Assert.Empty(Run(target, Write(await CompareAsync(model, target)), isContinuing));

        Assert.Equal("""
            Column Customers.OldName: OnlyInCompared
            Index Customers.IX_Balance: OnlyInCompared
            Index Customers.IX_OldName: OnlyInCompared
            CheckConstraint Customers.Old: OnlyInCompared
            Trigger Customers.TR_Old: OnlyInCompared
            Table Obsolete: OnlyInCompared
            Table Plain: ColumnOrder
            View Gone: OnlyInCompared
            """, string.Join('\n', (await CompareAsync(model, target)).Differences.Select(Describe)), ignoreLineEndingDifferences: true);
        CheckRows(target);
        Assert.Equal("2 bird", Read(target, "SELECT (SELECT count(*) FROM Kept) || ' ' || (SELECT d.Body FROM Search s JOIN Documents d ON d.rowid = s.rowid WHERE Search MATCH 'eight')"));
        Assert.Equal("10", Read(target, "INSERT INTO CustomerNames (Name, Email) VALUES ('New', 'new@x'); SELECT max(Id) FROM Customers"));
    }

    [Fact]
    public async Task OppositeDirectionAlsoWorks()
    {
        var (model, target) = CreateDatabases();

        Assert.Empty(Run(model, Write(await CompareAsync(target, model)), false));

        Assert.All((await CompareAsync(target, model)).Differences, difference => Assert.True(difference.State == DifferenceEnum.OnlyInCompared || difference.Name == "Label", Describe(difference)));
        CheckRows(model);
    }

    [Fact]
    public async Task DeletionsWorkWithoutTheirCommentMarks()
    {
        var (model, target) = CreateDatabases();
        var script = Write(await CompareAsync(model, target));
        var start = script.IndexOf("-- DELETIONS", StringComparison.Ordinal);
        var end = script.IndexOf("-- END:", start, StringComparison.Ordinal);

        Assert.Empty(Run(target, script[..start] + Activate(script[start..end]) + script[end..], false));

        Assert.Equal(["Table Plain: ColumnOrder"], (await CompareAsync(model, target)).Differences.Select(Describe));
        CheckRows(target);
    }

    // The commands are between the explanations, which stay comments.
    private static string Activate(string text)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var isCommand = false;
        for (var index = 0; index < lines.Length; index++)
        {
            isCommand = lines[index].Length > 0 && (isCommand || lines[index] == "-- SAVEPOINT step;");
            if (isCommand)
                lines[index] = lines[index].Length > 3 ? lines[index][3..] : "";
        }
        return string.Join('\n', lines);
    }

    private void CheckRows(string path)
    {
        Assert.Equal("1 Ada 10|2 Bob 20|5 Eve 5", Read(path, "SELECT group_concat(Id || ' ' || Name || ' ' || CAST(Balance AS INTEGER), '|') FROM (SELECT * FROM Customers ORDER BY Id)"));
        Assert.Equal("3 2 2 1 2 1 1 1", Read(path, """"
            SELECT (SELECT count(*) FROM Orders) || ' ' || (SELECT count(*) FROM "Été ""2026""") || ' ' || (SELECT count(*) FROM A) || ' ' || (SELECT count(*) FROM B)
                || ' ' || (SELECT count(*) FROM Pairs) || ' ' || (SELECT count(*) FROM Strict) || ' ' || (SELECT count(*) FROM Plain) || ' ' || (SELECT count(*) FROM Moved WHERE First = 'first')
            """"));
        Assert.Equal("9", Read(path, "SELECT seq FROM sqlite_sequence WHERE name = 'Customers'"));
        Assert.Equal("3,8", Read(path, "SELECT group_concat(rowid) FROM (SELECT rowid FROM Documents ORDER BY rowid)"));
        Assert.Equal("0 ok", Read(path, "SELECT (SELECT count(*) FROM pragma_foreign_key_check) || ' ' || (SELECT integrity_check FROM pragma_integrity_check)"));
    }

    #endregion

    #region Choices

    // What a choice needs can be absent from it. The script must then tell it instead of failing.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EachDifferenceCanBeChosenAlone(bool isOpposite)
    {
        var (model, target) = CreateDatabases();
        if (isOpposite)
            (model, target) = (target, model);
        var comparison = await CompareAsync(model, target);
        var problems = new List<string>();
        foreach (var difference in comparison.Differences)
        {
            var copy = Copy(target);
            var script = Write(comparison, difference);
            problems.AddRange(Run(copy, script, false).Select(error => $"{Describe(difference)}: {error}"));
            CheckRows(copy);
            var remains = (await CompareAsync(model, copy)).Differences.Any(item => Describe(item) == Describe(difference));
            if (remains && !script.Contains("NOT DONE") && difference.State != DifferenceEnum.OnlyInCompared)
                problems.Add($"{Describe(difference)}: not changed, and the script does not tell it");
        }

        Assert.Empty(problems);
    }

    [Theory]
    [InlineData("CREATE TABLE T (Id INTEGER PRIMARY KEY, A INT);", "CREATE TABLE T (Id INTEGER PRIMARY KEY, A INT, B TEXT DEFAULT 'x', C INT NOT NULL DEFAULT -1, D TEXT COLLATE NOCASE, E AS (A + 1));", false)]
    [InlineData("CREATE TABLE T (Id INTEGER PRIMARY KEY); CREATE TABLE P (Id INTEGER PRIMARY KEY);", "CREATE TABLE T (Id INTEGER PRIMARY KEY, PId INT REFERENCES P (Id)); CREATE TABLE P (Id INTEGER PRIMARY KEY);", false)]
    [InlineData("CREATE TABLE T (Id INTEGER PRIMARY KEY);", "CREATE TABLE T (Id INTEGER PRIMARY KEY, A TEXT DEFAULT CURRENT_TIMESTAMP);", true)]
    [InlineData("CREATE TABLE T (Id INTEGER PRIMARY KEY);", "CREATE TABLE T (Id INTEGER PRIMARY KEY, A INT DEFAULT (1 + 1), B TEXT DEFAULT abc, C TEXT DEFAULT TRUE);", true)]
    [InlineData("CREATE TABLE T (Id INTEGER PRIMARY KEY);", "CREATE TABLE T (Id INTEGER PRIMARY KEY, A INT UNIQUE);", true)]
    [InlineData("CREATE TABLE T (Id INT);", "CREATE TABLE T (Id INTEGER PRIMARY KEY AUTOINCREMENT);", true)]
    [InlineData("CREATE TABLE T (Id INTEGER PRIMARY KEY, A INT);", "CREATE TABLE T (Id INTEGER PRIMARY KEY DESC, A INT NOT NULL);", true)]
    [InlineData("CREATE TABLE T (Id INTEGER PRIMARY KEY, A INT NOT NULL ON CONFLICT IGNORE UNIQUE ON CONFLICT REPLACE, B TEXT, C TEXT, UNIQUE (B, C) ON CONFLICT FAIL);",
        "CREATE TABLE T (Id INTEGER, A INT NOT NULL ON CONFLICT REPLACE UNIQUE, B TEXT NOT NULL, C TEXT, UNIQUE (B, C) ON CONFLICT IGNORE, PRIMARY KEY (Id) ON CONFLICT ROLLBACK);", true)]
    [InlineData("CREATE TABLE T (Id INTEGER, A INT);", "CREATE TABLE T (Id INTEGER NOT NULL ON CONFLICT FAIL PRIMARY KEY ON CONFLICT IGNORE AUTOINCREMENT, A INT);", true)]
    public async Task TableIsCreatedAgainOnlyWhenAlterIsNotEnough(string present, string wanted, bool isCreatedAgain)
    {
        var (target, model) = (CreateDatabase(present), CreateDatabase(wanted));

        var script = Write(await CompareAsync(model, target));

        Assert.Empty(Run(target, script, false));
        Assert.Empty((await CompareAsync(model, target)).Differences);
        Assert.Equal(isCreatedAgain, script.Contains("RENAME TO"));
    }

    [Theory]
    [InlineData("CREATE TABLE T (Id INTEGER PRIMARY KEY, A INT, CHECK (A > 0) ON CONFLICT FAIL);", "CREATE TABLE T (Id INTEGER PRIMARY KEY, A INT NOT NULL CHECK (A > 0));", "ON CONFLICT")]
    [InlineData("CREATE TABLE T (Id INTEGER PRIMARY KEY, A INT CHECK (T.A > 0));", "CREATE TABLE T (Id INTEGER PRIMARY KEY, A INT NOT NULL CHECK (T.A > 0));", "present name")]
    [InlineData("CREATE VIRTUAL TABLE T USING fts5(A);", "CREATE VIRTUAL TABLE T USING fts5(A, B);", "virtual table")]
    [InlineData("CREATE TABLE t (Id INTEGER PRIMARY KEY);", "CREATE TABLE T (Id INTEGER PRIMARY KEY);", "capital letters")]
    [InlineData("CREATE TABLE T (Id INTEGER PRIMARY KEY, A INT); CREATE TABLE C (A INT REFERENCES T (Id));",
        "CREATE TABLE T (Id INTEGER, A INT PRIMARY KEY); CREATE TABLE C (A INT REFERENCES T (Id));", "foreign key needs the present key")]
    public async Task WhatCannotBeDoneIsTold(string present, string wanted, string reason)
    {
        var (target, model) = (CreateDatabase(present), CreateDatabase(wanted));

        var script = Write(await CompareAsync(model, target));

        Assert.Contains(reason, script);
        Assert.Empty(Run(target, script, false));
    }

    #endregion

    #region Safety

    // A wrong command at each place of the script. The file must stay the same.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ErrorAnywhereChangesNothing(bool isContinuing)
    {
        var (model, target) = CreateDatabases();
        var script = Write(await CompareAsync(model, target));
        var commands = Split(script);
        var end = commands.FindIndex(command => command.Contains("OR ROLLBACK"));
        var before = Dump(target);
        for (var index = commands.FindIndex(command => command.Contains("SAVEPOINT migration")); index < end; index++)
        {
            // Without its command, a step must be missing at the end. The savepoints and the list of the failed checks change nothing.
            if (commands[index].Contains("SAVEPOINT step") || commands[index].TrimEnd().EndsWith("Found IS NOT Expected;", StringComparison.Ordinal))
                continue;
            var copy = Copy(target);
            var wrong = commands.ToList();
            wrong[index] = "SELECT * FROM Missing;";
            Assert.NotEmpty(Run(copy, wrong, isContinuing));
            Assert.True(before == Dump(copy), $"Without this command, something was changed: {commands[index]}");
        }
    }

    // A full disk, for example, cancels the transaction itself. The next commands must not be saved one by one.
    [Fact]
    public async Task TransactionCancelledBySqliteChangesNothing()
    {
        var (model, target) = CreateDatabases();
        var commands = Split(Write(await CompareAsync(model, target)));
        var before = Dump(target);
        for (var index = commands.FindIndex(command => command.Contains("SAVEPOINT migration")) + 1; index < commands.Count; index++)
        {
            if (commands[index].Contains("PRAGMA legacy_alter_table = OFF"))
                break;

            // A command that fails can cancel the transaction, but a savepoint never does.
            if (commands[index - 1].Contains("SAVEPOINT"))
                continue;
            var copy = Copy(target);
            var wrong = commands.ToList();
            wrong.Insert(index, "ROLLBACK;");
            Assert.NotEmpty(Run(copy, wrong, true));
            Assert.True(before == Dump(copy), $"After a cancellation before this command, something was changed: {commands[index]}");
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(9)]
    public async Task FullFileChangesNothing(int freePages)
    {
        var (model, target) = CreateDatabases();
        var script = Write(await CompareAsync(model, target));
        var before = Dump(target);
        var limit = int.Parse(Read(target, "PRAGMA page_count")!) + freePages;

        Assert.Contains(Run(target, $"PRAGMA max_page_count = {limit};{script}", true), error => error.Contains("full"));
        Assert.Equal(before, Dump(target));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OpenTransactionWithForeignKeysChangesNothing(bool isContinuing)
    {
        var (model, target) = CreateDatabases();
        var before = Dump(target);

        var errors = Run(target, $"PRAGMA foreign_keys = ON; BEGIN; {Write(await CompareAsync(model, target))} COMMIT;", isContinuing);

        // Without its foreign keys off, a tool that stops does it before the end.
        Assert.NotEmpty(errors);
        Assert.True(!isContinuing || errors.Any(error => error.Contains("outside a transaction")));
        Assert.Equal(before, Dump(target));
    }

    [Theory]
    [InlineData("ALTER TABLE Customers ADD COLUMN Later TEXT")]
    [InlineData("CREATE INDEX IX_Later ON Customers (Id)")]
    [InlineData("CREATE TRIGGER TR_Later AFTER INSERT ON Customers BEGIN SELECT 1; END")]
    public async Task TableChangedAfterItsAnalysisIsNotCreatedAgain(string change)
    {
        var (model, target) = CreateDatabases();
        var script = Write(await CompareAsync(model, target));
        Read(target, change);
        var before = Dump(target);

        Assert.Contains(Run(target, script, true), error => error.Contains("Read its structure again"));
        Assert.Equal(before, Dump(target));
    }

    // The triggers disappear with their table or their view, so they have the same risk as the indexes.
    [Theory]
    [InlineData("CREATE TRIGGER X AFTER INSERT ON T BEGIN SELECT 1; END;", "DROP TRIGGER X; CREATE TRIGGER X AFTER INSERT ON T BEGIN SELECT 2; END;")]
    [InlineData("CREATE TRIGGER X INSTEAD OF INSERT ON V BEGIN SELECT 1; END;", "DROP TRIGGER X; CREATE TRIGGER X INSTEAD OF INSERT ON V BEGIN SELECT 2; END;")]
    [InlineData("", "CREATE TRIGGER X INSTEAD OF INSERT ON V BEGIN SELECT 2; END;")]
    public async Task TriggerChangedAfterItsAnalysisIsNotLost(string trigger, string change)
    {
        var target = CreateDatabase($"CREATE TABLE T (A INT); CREATE VIEW V AS SELECT A FROM T; {trigger}");
        var model = CreateDatabase($"CREATE TABLE T (A INT CHECK (A > 0)); CREATE VIEW V AS SELECT A + 1 AS A FROM T; {trigger}");
        var script = Write(await CompareAsync(model, target));
        Read(target, change);
        var before = Dump(target);

        Assert.Contains(Run(target, script, true), error => error.Contains("Read its structure again"));
        Assert.Equal(before, Dump(target));
    }

    // An editor can change the ends of the lines, in the script or in the texts of the database.
    [Theory]
    [InlineData("\n", "\r\n")]
    [InlineData("\r\n", "\n")]
    public async Task EndsOfTheLinesDoNotStopTheScript(string present, string saved)
    {
        var trigger = $"CREATE TRIGGER X AFTER INSERT ON T BEGIN{present}SELECT 1;{present}END;";
        var (model, target) = (CreateDatabase($"CREATE TABLE T (A INT CHECK (A > 0)); {trigger}"), CreateDatabase($"CREATE TABLE T (A INT); {trigger}"));

        Assert.Empty(Run(target, Write(await CompareAsync(model, target)).ReplaceLineEndings(saved), false));
    }

    [Fact]
    public async Task RebuildPreservesAnIndexRedefinedUnderTheSameNameAfterAnalysis()
    {
        var target = CreateDatabase("CREATE TABLE T (A INT, B INT); CREATE INDEX IX_T ON T (A);");
        var model = CreateDatabase("CREATE TABLE T (A INT, B INT CHECK (B > 0)); CREATE INDEX IX_T ON T (A);");
        var script = Write(await CompareAsync(model, target));

        Read(target, "DROP INDEX IX_T; CREATE UNIQUE INDEX IX_T ON T (B);");
        var before = Dump(target);
        var errors = Run(target, script, true);

        Assert.Equal(before, Dump(target));
        Assert.Contains(errors, error => error.Contains("Read its structure again"));
    }

    [Theory]
    [InlineData("INSERT INTO Customers (Name) VALUES (NULL)")]
    [InlineData("INSERT INTO Customers (Name, Balance) VALUES ('Poor', -1)")]
    [InlineData("INSERT INTO Customers (Name, Email, Balance) VALUES ('Twice', 'ADA@x', 1)")]
    public async Task RowsThatTheModelRefusesChangeNothing(string row)
    {
        var (model, target) = CreateDatabases();
        Read(target, row);
        var script = Write(await CompareAsync(model, target));
        var before = Dump(target);
        foreach (var isContinuing in new[] { false, true })
        {
            Assert.NotEmpty(Run(target, script, isContinuing));
            Assert.Equal(before, Dump(target));
        }
    }

    [Fact]
    public async Task OnlyNewBrokenForeignKeysAreRefused()
    {
        var present = "PRAGMA foreign_keys = OFF; CREATE TABLE P (Id INTEGER PRIMARY KEY); CREATE TABLE C (Id INTEGER PRIMARY KEY, A INT REFERENCES P (Id), B INT); INSERT INTO C VALUES (1, 7, NULL);";
        var model = CreateDatabase("CREATE TABLE P (Id INTEGER PRIMARY KEY); CREATE TABLE C (Id INTEGER PRIMARY KEY, A INT REFERENCES P (Id), B INT REFERENCES P (Id));");
        var target = CreateDatabase(present);
        var script = Write(await CompareAsync(model, target));
        var other = CreateDatabase($"{present} UPDATE C SET B = 8;");

        Assert.Empty(Run(target, script, false));
        Assert.NotEmpty(Run(other, script, false));
    }

    #endregion

    #region Databases

    private (string Model, string Target) CreateDatabases()
    {
        var rows = ReadFile("MigrationRows.sql");
        return (CreateDatabase(ReadFile("MigrationModel.sql") + rows),
            CreateDatabase($"{ReadFile("MigrationTarget.sql")}{rows} UPDATE Customers SET OldName = 'old'; INSERT INTO Obsolete VALUES (1, 1, 'x');"));
    }

    private static string ReadFile(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

    private string CreateDatabase(string sql)
    {
        var path = Path.Combine(Folder, $"{Guid.NewGuid():N}.db");
        Read(path, sql);
        return path;
    }

    private string Copy(string path)
    {
        var copy = Path.Combine(Folder, $"{Guid.NewGuid():N}.db");
        File.Copy(path, copy);
        return copy;
    }

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();

        // These files live only during a test, so nothing needs to wait for the disk.
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA synchronous = OFF";
        command.ExecuteNonQuery();
        return connection;
    }

    private static string? Read(string path, string sql)
    {
        using var connection = Open(path);
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar()?.ToString();
    }

    // The whole content, as SQL objects and rows.
    private static string Dump(string path)
    {
        using var connection = Open(path);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT type || ' ' || name || ' ' || ifnull(sql, '') FROM sqlite_master ORDER BY type, name";
        var lines = ReadLines(command);
        command.CommandText = "SELECT name FROM pragma_table_list WHERE schema = 'main' AND type IN ('table', 'shadow') AND name <> 'sqlite_schema' ORDER BY name";
        foreach (var name in ReadLines(command))
        {
            command.CommandText = $"SELECT * FROM \"{name.Replace("\"", "\"\"")}\"";
            lines.AddRange(ReadLines(command).Select(line => $"{name}: {line}"));
        }
        return string.Join('\n', lines);
    }

    private static List<string> ReadLines(SqliteCommand command)
    {
        using var reader = command.ExecuteReader();
        var lines = new List<string>();
        while (reader.Read())
            lines.Add(string.Join(" | ", Enumerable.Range(0, reader.FieldCount).Select(index => reader.GetValue(index) is byte[] bytes ? Convert.ToHexString(bytes) : reader.GetValue(index).ToString())));
        return lines;
    }

    private static List<string> Split(string script)
    {
        var commands = new List<string>();
        var start = 0;
        for (var end = script.IndexOf(';'); end >= 0; end = script.IndexOf(';', end + 1))
        {
            if (raw.sqlite3_complete(script[start..(end + 1)]) == 0)
                continue;
            commands.Add(script[start..(end + 1)]);
            start = end + 1;
        }
        return commands;
    }

    private static IList<string> Run(string path, string script, bool isContinuing) => Run(path, Split(script), isContinuing);

    /// <returns>The errors. The connection is then closed, which cancels what is not saved.</returns>
    private static IList<string> Run(string path, IList<string> commands, bool isContinuing)
    {
        using var connection = Open(path);
        var errors = new List<string>();
        var result = "";
        foreach (var sql in commands)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            try
            {
                result = command.ExecuteScalar()?.ToString() ?? result;
            }
            catch (SqliteException error)
            {
                errors.Add($"{error.Message} In: {sql.Trim()}");
                if (!isContinuing)
                    break;
            }
        }

        // The last message must always tell the truth.
        Assert.Equal(errors.Count == 0, result == "The whole script was run.");
        return errors;
    }

    #endregion

    #region Script of one table

    /// <summary>The script of each table creates the same table again. Only the triggers are left out, as the scripts say.</summary>
    [Fact]
    public async Task TableScriptsCreateTheSameTables()
    {
        var (model, _) = CreateDatabases();
        var target = Path.Combine(Folder, "tables.db");
        var structure = await new DatabaseAnalysis(new EntityFactory(), new TestLogger()).GetStructureAsync(new ConnectionSettings { DatabaseFilePath = model }.ToJson());
        using (var connection = new SqliteConnection($"Data Source={target};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            foreach (var table in structure.Tables)
            {
                command.CommandText = new SqlSyntax().WriteTableCreation(table, structure);
                command.ExecuteNonQuery();
            }
        }

        var remaining = (await CompareAsync(model, target)).Differences.Where(difference => difference.DatabaseObjectType != DatabaseObjectTypeEnum.View).Select(Describe);
        Assert.All(remaining, text => Assert.StartsWith("Trigger ", text));
    }

    #endregion

    #region Comparison

    private static async Task<IDatabaseComparison> CompareAsync(string reference, string compared)
    {
        var factory = new EntityFactory();
        var structures = new StructureRepositoryStub();
        foreach (var path in new[] { reference, compared })
            structures.Saved.Add(await new DatabaseAnalysis(factory, new TestLogger()).GetStructureAsync(new ConnectionSettings { DatabaseFilePath = path }.ToJson()));
        return (await new DatabaseComparisonService(structures, new SyntaxServiceStub()).CompareAsync(
            factory.CreateDatabase(0, "Model", null, null, null), factory.CreateDatabase(1, "Target", null, null, null)))!;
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
