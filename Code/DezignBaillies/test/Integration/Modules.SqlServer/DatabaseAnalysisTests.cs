using System.Diagnostics;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Databases;
using SqlServer;
using Xunit;

namespace Integration;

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
            archive.Customers: Id int, OriginId int
              FK_Origin -> sales.Customers (OriginId = Id)
            dbo.Prices: Id int, StartsAt datetime2(7), EndsAt datetime2(7); key Id
            dbo.PricesHistory: Id int, StartsAt datetime2(7), EndsAt datetime2(7)
            sales.Customers: Id int, Code Code, Name nvarchar(50), Notes varchar(max)?, SponsorId int?; key Id
              FK_Sponsor -> sales.Customers (SponsorId = Id)
            sales.Order ]lines: OrderNumber int, OrderYear smallint, Line int
              FK_Lines_Orders -> sales.Orders (OrderYear = Year, OrderNumber = Number)
            sales.Orders: Number int, Year smallint, Price decimal(10,2), Tax numeric(12,3)?, Place geography?, CreatedAt datetime2(3); key Year, Number
            """, Describe(structure), ignoreLineEndingDifferences: true);
        Assert.Equal("PK_Orders", structure.Schemas.Single(schema => schema.Name == "sales").Tables.Single(table => table.Name == "Orders").PrimaryKey!.Name);
        Assert.Empty(Logger.Messages);
    }

    [Fact]
    public async Task LimitedLoginReadsWhatItCanSeeAndIsWarned()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateLimitedSettings().ToJson());

        Assert.Equal(["archive.Customers", "sales.Orders"],
            structure.Schemas.SelectMany(schema => schema.Tables).Select(table => $"{table.SchemaName}.{table.Name}"));
        Assert.Contains(Logger.Messages, message => message.Contains("VIEW DEFINITION"));
        Assert.Contains(Logger.Messages, message => message.Contains("'FK_Origin' of table 'Customers' ignored"));
        Assert.DoesNotContain(Logger.Messages, message => message.Contains(server.Password));
    }

    [Fact]
    public async Task OnlyTheDatabasesOfTheLoginAreListed()
    {
        Assert.Equal(["Shop"], await ServerConnection.GetDatabaseNamesAsync(server.CreateLimitedSettings().ToJson()));
    }

    [Fact]
    public async Task ConnectionSucceedsWithEachLocalAuthentication()
    {
        Assert.Equal((true, null), await Analysis.TryConnectionAsync(server.CreateSettings().ToJson()));
        Assert.Equal((true, null), await Analysis.TryConnectionAsync(server.CreateLimitedSettings().ToJson()));
    }

    [Fact]
    public async Task FailuresAreExplainedWithoutThePassword()
    {
        var wrongPassword = server.CreateLimitedSettings();
        wrongPassword.Password = "Wrong-Secret";
        Assert.Contains("refused the login", await GetErrorAsync(wrongPassword));

        Assert.Contains("'Missing' does not exist", await GetErrorAsync(server.CreateSettings("Missing")));
        Assert.Equal("Enter the database.", await GetErrorAsync(server.CreateSettings("")));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Analysis.ExtractStructureAsync(wrongPassword.ToJson()));
        Assert.DoesNotContain("Wrong-Secret", error.ToString());
    }

    [Fact]
    public async Task UnreachableServerIsReportedInTime()
    {
        var watch = Stopwatch.StartNew();
        var error = await GetErrorAsync(new ConnectionSettings { Server = "tcp:server.invalid", Database = "Sales", ConnectTimeout = 2 });

        Assert.Contains("SQL Server", error);
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 10);
    }

    private async Task<string> GetErrorAsync(ConnectionSettings settings)
    {
        var (success, errorMessage) = await Analysis.TryConnectionAsync(settings.ToJson());
        Assert.False(success);
        Assert.DoesNotContain("Wrong-Secret", errorMessage);
        return errorMessage!;
    }

    private static string Describe(IDatabaseStructure structure) => string.Join("\n",
        from schema in structure.Schemas
        from table in schema.Tables
        select $"{schema.Name}.{table.Name}: "
            + string.Join(", ", table.Columns.Select(column => $"{column.Name} {column.DataType}{(column.IsNullable ? "?" : "")}"))
            + (table.PrimaryKey is null ? "" : $"; key {string.Join(", ", table.PrimaryKey.Columns.Select(column => column.Name))}")
            + string.Concat(table.ForeignKeys.Select(key => $"\n  {key.Name} -> {key.ReferencedTable.SchemaName}.{key.ReferencedTable.Name}"
                + $" ({string.Join(", ", key.ColumnPairs.Select(pair => $"{pair.SourceColumn.Name} = {pair.ReferencedColumn.Name}"))})")));
}
