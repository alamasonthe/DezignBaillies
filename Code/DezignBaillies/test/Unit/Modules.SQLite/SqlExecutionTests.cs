using System.IO;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Contributions;
using Microsoft.Data.Sqlite;
using SQLite;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class SqlExecutionTests : IDisposable
{
    private string Folder { get; set; } = Directory.CreateTempSubdirectory("DezignBaillies").FullName;
    private string FilePath => Path.Combine(Folder, "data.db");

    public SqlExecutionTests()
    {
        using var connection = new SqliteConnection($"Data Source={FilePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE "a ""b"" ]" (Id INTEGER, Text TEXT, Size REAL, File BLOB, Day DATE);
            INSERT INTO "a ""b"" ]" VALUES (1, 'NULL', 1.5, zeroblob(3000), 'not a day'), (NULL, NULL, NULL, NULL, NULL), ('text', '', 9007199254740993, x'', 20260101);
            CREATE TABLE Long (Text TEXT);
            INSERT INTO Long VALUES (printf('%.2000c', 'x'));
            WITH numbers(n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM numbers WHERE n < 150) INSERT INTO Long SELECT n FROM numbers;
            CREATE VIEW Endless AS WITH RECURSIVE numbers(n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM numbers) SELECT count(*) AS n FROM numbers;
            """;
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        Directory.Delete(Folder, true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task EachValueKeepsItsOwnType()
    {
        var result = await ReadTableAsync("a \"b\" ]");
        Assert.Equal(["Id", "Text", "Size", "File", "Day"], result.ColumnNames);
        Assert.Equal([["1", "NULL", "1.5", "Binary, 3000 bytes", "not a day"], [null, null, null, null, null], ["text", "", "9007199254740992", "Binary, 0 bytes", "20260101"]], result.Rows);
    }

    [Fact]
    public async Task RowsAndTextsAreLimited()
    {
        var result = await ReadTableAsync("Long");
        Assert.Equal((100, 1001, '…'), (result.Rows.Count, result.Rows[0][0]!.Length, result.Rows[0][0]![^1]));
    }

    [Fact]
    public async Task FileCannotBeChanged()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAsync("DELETE FROM Long", 30, TestContext.Current.CancellationToken));
        Assert.Equal(100, (await ReadTableAsync("Long")).Rows.Count);
    }

    [Fact]
    public async Task EndlessQueryStops()
    {
        var query = new SqlSyntax().WriteFirstRowsQuery("main", "Endless", 100)!;
        await Assert.ThrowsAsync<TimeoutException>(() => Task.Run(() => ReadAsync(query, 0.3, TestContext.Current.CancellationToken)));

        using var source = new CancellationTokenSource(300);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Task.Run(() => ReadAsync(query, 60, source.Token)));
    }

    [Fact]
    public async Task ErrorsAreForTheUser()
    {
        Assert.Contains("analyze it again", (await Assert.ThrowsAsync<InvalidOperationException>(() => ReadTableAsync("Missing"))).Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new SqlExecution(new EntityFactory()).ReadAsync("wrong", "", 10, TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken));
        Directory.Delete(Folder, true);
        Assert.Contains("cannot be opened", (await Assert.ThrowsAsync<InvalidOperationException>(() => ReadTableAsync("Long"))).Message);
        Directory.CreateDirectory(Folder);
    }

    private Task<IQueryResult> ReadTableAsync(string name) => ReadAsync(new SqlSyntax().WriteFirstRowsQuery("main", name, 100)!, 30, TestContext.Current.CancellationToken);

    private Task<IQueryResult> ReadAsync(string query, double seconds, CancellationToken cancellationToken) =>
        new SqlExecution(new EntityFactory()).ReadAsync(new ConnectionSettings { DatabaseFilePath = FilePath }.ToJson(), query, 1000, TimeSpan.FromSeconds(seconds), cancellationToken);
}
