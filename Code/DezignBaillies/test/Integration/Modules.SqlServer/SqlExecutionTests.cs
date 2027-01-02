using DezignBaillies.Application;
using DezignBaillies.Contracts.Sql;
using SqlServer;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public class SqlExecutionTests(TemporaryServer server)
{
    [Fact]
    public async Task ValuesBecomeTexts()
    {
        var database = await server.CreateDatabaseFromAsync("Links");
        await server.ExecuteAsync(database, """
            CREATE TABLE dbo.[a ]] 'b'] (Id int, Name nvarchar(max), Price decimal(38,10), Paid money, Size float, IsOpen bit, Day date, Moment datetime2, Zoned datetimeoffset(0), Hour time(0), Code uniqueidentifier, Data varbinary(max), Version rowversion, Tree hierarchyid, Place geography, Content xml, Other sql_variant);
            INSERT INTO dbo.[a ]] 'b'] (Id, Name, Price, Paid, Size, IsOpen, Day, Moment, Zoned, Hour, Code, Data, Tree, Place, Content, Other)
            VALUES (1, REPLICATE(CAST(N'é' AS nvarchar(max)), 5000), 1234567890123456789012345678.0123456789, 1.5, 0.1, 1, '2026-02-03', '2026-02-03 04:05:06.7', '2026-02-03 04:05:06 +02:00', '04:05:06', '00000000-0000-0000-0000-000000000001', CAST(REPLICATE(CAST('x' AS varchar(max)), 200000) AS varbinary(max)), '/1/', geography::Point(1, 2, 4326), '<a/>', N'any');
            INSERT INTO dbo.[a ]] 'b'] (Id, Name) VALUES (NULL, N'');
            """);

        var result = await ReadTableAsync(database, "dbo", "a ] 'b'");

        Assert.Equal("Id Name Price Paid Size IsOpen Day Moment Zoned Hour Code Data Version Tree Place Content Other", string.Join(' ', result.ColumnNames));
        Assert.Equal(new string('é', 1000) + "…", result.Rows[0][1]);
        Assert.Equal(["1", "1234567890123456789012345678.0123456789", "1.5000", "0.1", "1", "2026-02-03", "2026-02-03 04:05:06.7", "2026-02-03 04:05:06 +02:00", "04:05:06", "00000000-0000-0000-0000-000000000001", "Binary, 200000 bytes", "Binary, 8 bytes", "Binary, 1 bytes", "Binary, 22 bytes", "<a />", "any"],
            result.Rows[0].Where((_, index) => index != 1));
        Assert.Equal((null, "", null, "Binary, 8 bytes"), (result.Rows[1][0], result.Rows[1][1], result.Rows[1][2], result.Rows[1][12]));
    }

    [Fact]
    public async Task OnlyTheFirstRowsAreRead()
    {
        var result = await ReadAsync("master", "SELECT TOP (100) * FROM sys.all_objects;", 30, TestContext.Current.CancellationToken);
        Assert.Equal(100, result.Rows.Count);
    }

    [Fact]
    public async Task LongQueryStops()
    {
        var query = "WAITFOR DELAY '00:01:00'; SELECT 1;";
        await Assert.ThrowsAsync<TimeoutException>(() => ReadAsync("Shop", query, 0.5, TestContext.Current.CancellationToken));
        using var source = new CancellationTokenSource(1500);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ReadAsync("Shop", query, 60, source.Token));
    }

    [Fact]
    public async Task ErrorsNeverShowAValue()
    {
        Assert.Contains("Read the structure of the database again", (await Assert.ThrowsAsync<InvalidOperationException>(() => ReadTableAsync("Shop", "dbo", "Missing"))).Message);
        Assert.Equal("SQL Server could not read the data (error 245).",
            (await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAsync("Shop", "SELECT CAST(name AS int) FROM sys.objects", 30, TestContext.Current.CancellationToken))).Message);
        var limited = new SqlExecution(new EntityFactory()).ReadAsync(server.CreateLimitedSettings("Details").ToJson(), new SqlSyntax().WriteFirstRowsQuery("dbo", "Parents", 100)!, 1000, TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        Assert.Contains("does not have the permission", (await Assert.ThrowsAsync<InvalidOperationException>(() => limited)).Message);
    }

    private Task<IResultSet> ReadTableAsync(string database, string schema, string name) =>
        ReadAsync(database, new SqlSyntax().WriteFirstRowsQuery(schema, name, 100)!, 30, TestContext.Current.CancellationToken);

    private Task<IResultSet> ReadAsync(string database, string query, double seconds, CancellationToken cancellationToken) =>
        new SqlExecution(new EntityFactory()).ReadAsync(server.CreateSettings(database).ToJson(), query, 1000, TimeSpan.FromSeconds(seconds), cancellationToken);
}
