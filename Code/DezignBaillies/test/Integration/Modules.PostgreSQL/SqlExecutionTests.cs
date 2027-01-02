using DezignBaillies.Application;
using DezignBaillies.Contracts.Sql;
using PostgreSQL;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
[Collection("PostgreSQL server")]
public class SqlExecutionTests(TemporaryServer server) : IAsyncDisposable
{
    public async ValueTask DisposeAsync()
    {
        await server.DeleteAddedDatabasesAsync();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task ServerWritesEveryType()
    {
        var database = await server.CreateDatabaseFromAsync("MigrationModel");
        await server.ExecuteAsync(database, """
            CREATE TABLE "a ""b'" (id integer, name text, price numeric, is_open boolean, day date, moment timestamp, data bytea, numbers integer[], content jsonb, state mood, home place);
            INSERT INTO "a ""b'" VALUES (1, repeat('é', 5000), 1234567890123456789012345678901234567890.5, true, '2026-02-03', '2026-02-03 04:05:06.7', decode(repeat('ab', 200000), 'hex'), '{1,NULL}', '{"a": 1}', 'happy', ('Lyon', NULL)),
                (NULL, '', NULL, NULL, NULL, NULL, '', NULL, NULL, NULL, NULL);
            """);

        var result = await ReadTableAsync(database, "public", "a \"b'");

        Assert.Equal("id name price is_open day moment data numbers content state home", string.Join(' ', result.ColumnNames));
        Assert.Equal(new string('é', 1000) + "…", result.Rows[0][1]);
        Assert.Equal(["1", "1234567890123456789012345678901234567890.5", "t", "2026-02-03", "2026-02-03 04:05:06.7", "Binary, 200000 bytes", "{1,NULL}", "{\"a\": 1}", "happy", "(Lyon,)"],
            result.Rows[0].Where((_, index) => index != 1));
        Assert.Equal((null, "", null, "Binary, 0 bytes"), (result.Rows[1][0], result.Rows[1][1], result.Rows[1][2], result.Rows[1][6]));
        Assert.Contains("must refresh it", (await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await server.ExecuteAsync(database, "CREATE MATERIALIZED VIEW empty_rows AS SELECT 1 AS id WITH NO DATA");
            await ReadTableAsync(database, "public", "empty_rows");
        })).Message);
    }

    [Fact]
    public async Task ServerRefusesAnyChange()
    {
        var database = await server.CreateDatabaseFromAsync("MigrationModel");
        await server.ExecuteAsync(database, """
            INSERT INTO countries (id, name) VALUES (1, 'France');
            CREATE FUNCTION remove_countries() RETURNS integer LANGUAGE sql AS 'DELETE FROM countries; SELECT 1';
            CREATE VIEW dangerous AS SELECT remove_countries() AS id;
            """);
        Assert.Contains("the application refuses it", (await Assert.ThrowsAsync<InvalidOperationException>(() => ReadTableAsync(database, "public", "dangerous"))).Message);
        Assert.Single((await ReadTableAsync(database, "public", "countries")).Rows);
    }

    [Fact]
    public async Task LongQueryStopsAndErrorsNeverShowAValue()
    {
        await Assert.ThrowsAsync<TimeoutException>(() => ReadAsync("shop", "SELECT pg_sleep(60)", 0.5, TestContext.Current.CancellationToken));
        using var source = new CancellationTokenSource(1500);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ReadAsync("shop", "SELECT pg_sleep(60)", 60, source.Token));

        Assert.Contains("Read the structure of the database again", (await Assert.ThrowsAsync<InvalidOperationException>(() => ReadTableAsync("shop", "public", "missing"))).Message);
        Assert.Equal("PostgreSQL could not read the data (error 22P02).",
            (await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAsync("shop", "SELECT datname::text::integer FROM pg_database", 30, TestContext.Current.CancellationToken))).Message);
        Assert.Equal(100, (await ReadTableAsync("shop", "pg_catalog", "pg_proc")).Rows.Count);
    }

    private Task<IResultSet> ReadTableAsync(string database, string schema, string name) =>
        ReadAsync(database, new SqlSyntax().WriteFirstRowsQuery(schema, name, 100)!, 30, TestContext.Current.CancellationToken);

    private Task<IResultSet> ReadAsync(string database, string query, double seconds, CancellationToken cancellationToken) =>
        new SqlExecution(new EntityFactory()).ReadAsync(server.CreateSettings(database).ToJson(), query, 1000, TimeSpan.FromSeconds(seconds), cancellationToken);
}
