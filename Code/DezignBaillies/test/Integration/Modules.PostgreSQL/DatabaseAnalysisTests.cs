using System.Diagnostics;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Structure;
using PostgreSQL;
using Xunit;

namespace Integration;

// One test turns the encryption of the shared server off, so no other test may use the server at the same time.
[Collection("PostgreSQL server")]
[Trait("Nature", "Integration")]
public class DatabaseAnalysisTests(TemporaryServer server)
{
    private TestLogger Logger { get; set; } = new();
    private DatabaseAnalysis Analysis => new(new EntityFactory(), Logger);

    [Fact]
    public async Task CompleteStructureIsRead()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateSettings().ToJson());

        Assert.Equal("""
            archive.customers: id bigint, origin_id integer
              fk_origin -> sales.customers (origin_id = id)
            archive.remote: id integer?
            public.Customers: id integer?
            public.uses_extension: id integer?
            sales.Order "lines: order_number integer, order_year smallint
              fk_lines_orders -> sales.orders (order_year = year, order_number = number)
            sales.customers: id integer, code sales.code, name character varying(50), tags text[]?, sponsor_id integer?; key id
              fk_sponsor -> sales.customers (sponsor_id = id)
            sales.orders: number integer, year smallint, price numeric(10,2), tax numeric?, state sales.state?, customer_id integer?, created_at timestamp(3) with time zone; key year, number
              fk_customer -> sales.customers (customer_id = id)
            sales.orders_2025: number integer, year smallint, price numeric(10,2), tax numeric?, state sales.state?, customer_id integer?, created_at timestamp(3) with time zone; key year, number
            view sales.customer_names: name character varying(50)?, code sales.code, twice integer?
            view sales.totals: year smallint?, total numeric?
            procedure sales.add_order: code sales.code Input, number integer InputOutput, $3 integer Input, $4 numeric Input, state sales.state Output
            """, Describe(structure), ignoreLineEndingDifferences: true);
        Assert.Equal("pk_orders", structure.Schemas.Single(schema => schema.Name == "sales").Tables.Single(table => table.Name == "orders").PrimaryKey!.Name);
        Assert.Contains("'fk_extension' of table 'uses_extension' ignored", Assert.Single(Logger.Messages));
    }

    [Fact]
    public async Task SqlTextsAreComplete()
    {
        var sources = GetSources(await Analysis.ExtractStructureAsync(server.CreateSettings().ToJson()));

        Assert.StartsWith("CREATE VIEW sales.customer_names WITH (security_barrier=true) AS\n SELECT", sources.Single(item => item.Name == "customer_names").Definition);
        Assert.StartsWith("CREATE MATERIALIZED VIEW sales.totals AS\n SELECT", sources.Single(item => item.Name == "totals").Definition);
        var procedure = sources.Single(item => item.Name == "add_order").Definition;
        Assert.StartsWith("CREATE OR REPLACE PROCEDURE sales.add_order(", procedure);
        Assert.Contains("-- It's a comment.", procedure);
    }

    [Fact]
    public async Task ObjectsUsedByEachObjectAreRead()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateSettings("links").ToJson());
        var sources = GetSources(structure);

        // Tables; views; procedures; functions.
        Assert.Equal("""
            public.add_total:
            public.atomic: public.orders, sales.customers; public.direct; ; public.count_orders
            public.catalog:
            public.constant:
            public.count_orders: public.orders; ; ; public.twice(integer)
            public.counts_only: public.orders
            public.direct: public.customers, public.orders
            public.everything: public.customers, public.orders
            public.functions: ; ; ; public.count_orders, public.twice(integer), public.twice(numeric)
            public.nested: sales.customers; public.direct, sales.names
            public.of_stored: ; public.stored
            public.recursion: public.orders
            public.stored: public.orders; ; ; public.total
            public.total: ; ; ; public.add_total
            public.twice(integer):
            public.twice(numeric):
            public.whole_rows: public.orders
            sales.names: sales.customers
            """, DescribeLinks(sources.Where(item => item.Dependencies is not null)), ignoreLineEndingDifferences: true);

        // The links lead to the objects of the structure.
        Assert.All(sources.SelectMany(item => item.Dependencies?.Tables ?? []), table => Assert.Contains(table, structure.Schemas.SelectMany(schema => schema.Tables)));
        Assert.All(sources.SelectMany(item => item.Dependencies?.Functions ?? []), function => Assert.Contains(function, sources));

        // The view of the information schema.
        Assert.Contains("(1)", Assert.Single(Logger.Messages));
    }

    [Fact]
    public async Task ColumnsUsedInEachTableAreRead()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateSettings("links").ToJson());

        // A row used as a whole hides which columns are used.
        Assert.Equal("""
            public.atomic: customers(id, name), orders(total)
            public.count_orders: orders(id, customer_id)
            public.counts_only: orders()
            public.direct: customers(id, name), orders(customer_id, total)
            public.everything: customers(id), orders(id, customer_id, total)
            public.nested: customers()
            public.recursion: orders(id)
            public.stored: orders(total)
            public.whole_rows: orders(?)
            sales.names: customers(name)
            """, DescribeColumns(structure), ignoreLineEndingDifferences: true);
    }

    [Fact]
    public async Task BodiesThatPostgreSQLDoesNotFollowAreExplained()
    {
        var sources = GetSources(await Analysis.ExtractStructureAsync(server.CreateSettings("links").ToJson()));

        var unknown = sources.Where(item => item.Dependencies is null).ToList();
        Assert.Equal(["block", "block_body", "text_body"], unknown.Select(item => item.Name));
        Assert.Contains("\"plpgsql\"", unknown[0].DependenciesError);
        Assert.Contains("\"sql\"", unknown[2].DependenciesError);
        Assert.All(unknown, item => Assert.StartsWith("CREATE OR REPLACE", item.Definition));

        // An aggregate has no SQL text.
        Assert.Equal(["total"], sources.Where(item => item.Definition is null).Select(item => item.Name));
    }

    [Fact]
    public async Task UserWithoutAnyRightReadsTheSameStructure()
    {
        // The catalogs of PostgreSQL are visible to everyone.
        var complete = await Analysis.ExtractStructureAsync(server.CreateSettings("links").ToJson());
        var limited = await Analysis.ExtractStructureAsync(server.CreateLimitedSettings("links").ToJson());

        Assert.Equal(Describe(complete), Describe(limited));
        Assert.Equal(GetSources(complete).Select(item => item.Definition), GetSources(limited).Select(item => item.Definition));
    }

    [Fact]
    public async Task DatabasesThatTheUserCanOpenAreListed()
    {
        Assert.Equal(["details", "links", "postgres", "shop"], await ServerConnection.GetDatabaseNamesAsync(server.CreateLimitedSettings().ToJson()));

        // This user cannot open the database "postgres".
        var refused = server.CreateLimitedSettings();
        refused.UserName = "refused";
        Assert.Equal(["details", "links", "postgres", "shop"], await ServerConnection.GetDatabaseNamesAsync(refused.ToJson()));
        refused.Database = "";
        await Assert.ThrowsAsync<InvalidOperationException>(() => ServerConnection.GetDatabaseNamesAsync(refused.ToJson()));
    }

    [Fact]
    public async Task ConnectionSucceedsWithEachAuthentication()
    {
        Assert.Equal((true, null), await Analysis.TryConnectionAsync(server.CreateLimitedSettings().ToJson()));

        var file = server.CreateLimitedSettings();
        file.Authentication = AuthenticationEnum.PasswordFile;
        file.PasswordFilePath = server.PasswordFilePath;
        Assert.Equal((true, null), await Analysis.TryConnectionAsync(file.ToJson()));

        var certificate = server.CreateSettings();
        certificate.Authentication = AuthenticationEnum.NoPassword;
        certificate.UserName = "certificate";
        certificate.ClientCertificatePath = server.ClientCertificatePath;
        certificate.ClientKeyPath = server.ClientKeyPath;
        certificate.ClientKeyPassword = server.ClientKeyPassword;
        Assert.Equal((true, null), await Analysis.TryConnectionAsync(certificate.ToJson()));

        var trusted = server.CreateSettings();
        trusted.Authentication = AuthenticationEnum.NoPassword;
        trusted.UserName = "trusted";
        Assert.Equal((true, null), await Analysis.TryConnectionAsync(trusted.ToJson()));

        var windows = server.CreateSettings();
        windows.Authentication = AuthenticationEnum.Windows;
        windows.UserName = "windows";
        Assert.Equal((true, null), await Analysis.TryConnectionAsync(windows.ToJson()));
    }

    [Theory]
    [InlineData(EncryptionEnum.Disable, "127.0.0.1", false, null)]
    [InlineData(EncryptionEnum.Prefer, "127.0.0.1", false, null)]
    [InlineData(EncryptionEnum.Require, "127.0.0.1", false, null)]
    [InlineData(EncryptionEnum.VerifyCa, "127.0.0.1", true, null)]
    [InlineData(EncryptionEnum.VerifyCa, "127.0.0.1", false, "does not trust the certificate")]
    [InlineData(EncryptionEnum.VerifyFull, "localhost", true, null)]
    [InlineData(EncryptionEnum.VerifyFull, "localhost", false, "does not trust the certificate")]
    [InlineData(EncryptionEnum.VerifyFull, "127.0.0.1", true, "does not trust the certificate")]
    public async Task EachEncryptionChecksWhatItSays(EncryptionEnum encryption, string host, bool knowsRoot, string? expectedError)
    {
        var settings = server.CreateLimitedSettings();
        settings.Server = host;
        settings.Encryption = encryption;
        settings.RootCertificatePath = knowsRoot ? settings.RootCertificatePath : "";

        if (expectedError is null)
            Assert.Equal((true, null), await Analysis.TryConnectionAsync(settings.ToJson()));
        else
            Assert.Contains(expectedError, await GetErrorAsync(settings));
    }

    [Fact]
    public async Task ServerWithoutEncryptionIsExplained()
    {
        await SetEncryptionAsync("off");
        try
        {
            var settings = server.CreateLimitedSettings();
            Assert.Contains("If the server does not support encryption", await GetErrorAsync(settings));

            settings.Encryption = EncryptionEnum.Prefer;
            Assert.Equal((true, null), await Analysis.TryConnectionAsync(settings.ToJson()));
        }
        finally
        {
            await SetEncryptionAsync("on");
        }
    }

    // The server reads its settings again a short time after the request.
    private async Task SetEncryptionAsync(string value)
    {
        await server.ExecuteAsync("postgres", $"ALTER SYSTEM SET ssl = {value}");
        await server.ExecuteAsync("postgres", "SELECT pg_reload_conf()");
        await Task.Delay(1000, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FailuresAreExplainedWithoutThePassword()
    {
        var wrongPassword = server.CreateLimitedSettings();
        wrongPassword.Password = "Wrong-Secret";
        Assert.Contains("refused the login", await GetErrorAsync(wrongPassword));

        Assert.Equal("The database 'missing' does not exist on this server.", await GetErrorAsync(server.CreateLimitedSettings("missing")));
        Assert.Equal("This user cannot open the database 'closed'.", await GetErrorAsync(server.CreateLimitedSettings("closed")));
        Assert.Equal("Enter the database.", await GetErrorAsync(server.CreateSettings("")));

        var missingFile = server.CreateSettings();
        missingFile.RootCertificatePath = "missing.crt";
        Assert.Contains("missing.crt", await GetErrorAsync(missingFile));

        var closedPort = server.CreateSettings();
        closedPort.Port = 1;
        Assert.Contains("cannot be reached on port 1", await GetErrorAsync(closedPort));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Analysis.ExtractStructureAsync(wrongPassword.ToJson()));
        Assert.DoesNotContain("Wrong-Secret", error.ToString());
    }

    [Fact]
    public async Task UnreachableServerIsReportedInTime()
    {
        var watch = Stopwatch.StartNew();
        var settings = new ConnectionSettings { Server = "server.invalid", Database = "sales", UserName = "user", Password = "Wrong-Secret", ConnectTimeout = 2 };

        Assert.Contains("server.invalid", await GetErrorAsync(settings));
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 10);
    }

    private async Task<string> GetErrorAsync(ConnectionSettings settings)
    {
        var (success, errorMessage) = await Analysis.TryConnectionAsync(settings.ToJson());
        Assert.False(success);
        Assert.DoesNotContain("Wrong-Secret", errorMessage);
        return errorMessage!;
    }

    private static IList<IDependentObject> GetSources(IDatabaseStructure structure) => structure.Schemas
        .SelectMany(schema => schema.Views.Concat<IDependentObject>(schema.StoredProcedures).Concat(schema.Functions)).ToList();

    // Tables; views; procedures; functions.
    private static string DescribeLinks(IEnumerable<IDependentObject> sources) => string.Join("\n", sources
        .Select(source => ($"{source.SchemaName}.{source.Name}: " + string.Join("; ",
            GetNames(source.Dependencies!.Tables.Select(table => (table.SchemaName, table.Name))),
            GetNames(source.Dependencies.Views.Select(used => (used.SchemaName, used.Name))),
            GetNames(source.Dependencies.StoredProcedures.Select(used => (used.SchemaName, used.Name))),
            GetNames(source.Dependencies.Functions.Select(used => (used.SchemaName, used.Name))))).TrimEnd(' ', ';'))
        .Order(StringComparer.Ordinal));

    private static string DescribeColumns(IDatabaseStructure structure) => string.Join("\n", structure.Schemas
        .SelectMany(schema => schema.Views.Concat<IDependentObject>(schema.StoredProcedures).Concat(schema.Functions))
        .Where(source => source.Dependencies?.Tables.Count > 0)
        .Select(source => $"{source.SchemaName}.{source.Name}: " + string.Join(", ", source.Dependencies!.Tables
            .Select(table => $"{table.Name}({(source.Dependencies.UsedColumns[table] is { } columns ? string.Join(", ", columns.Select(column => column.Name)) : "?")})")
            .Order(StringComparer.Ordinal)))
        .Order(StringComparer.Ordinal));

    private static string GetNames(IEnumerable<(string Schema, string Name)> items) =>
        string.Join(", ", items.Select(item => $"{item.Schema}.{item.Name}").Order(StringComparer.Ordinal));

    private static string Describe(IDatabaseStructure structure) => string.Join("\n",
        [
            DescribeTables(structure),
            .. structure.Schemas.SelectMany(schema => schema.Views).Select(view => $"view {view.SchemaName}.{view.Name}: {Describe(view.Columns)}"),
            .. structure.Schemas.SelectMany(schema => schema.StoredProcedures)
                .OrderBy(procedure => procedure.SchemaName)
                .Select(procedure => $"procedure {procedure.SchemaName}.{procedure.Name}: "
                    + string.Join(", ", procedure.Parameters.Select(parameter => $"{parameter.Name} {parameter.DataType} {parameter.Direction}")))
        ]);

    private static string Describe(IList<IColumn> columns) =>
        string.Join(", ", columns.Select(column => $"{column.Name} {column.DataType}{(column.IsNullable ? "?" : "")}"));

    private static string DescribeTables(IDatabaseStructure structure) => string.Join("\n",
        from schema in structure.Schemas
        from table in schema.Tables
        select $"{schema.Name}.{table.Name}: "
            + Describe(table.Columns)
            + (table.PrimaryKey is null ? "" : $"; key {string.Join(", ", table.PrimaryKey.Columns.Select(column => column.Name))}")
            + string.Concat(table.ForeignKeys.Select(key => $"\n  {key.Name} -> {key.ReferencedTable.SchemaName}.{key.ReferencedTable.Name}"
                + $" ({string.Join(", ", key.ColumnPairs.Select(pair => $"{pair.SourceColumn.Name} = {pair.ReferencedColumn.Name}"))})")));
}
