using System.IO;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Databases;
using Microsoft.Data.Sqlite;
using SQLite;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public sealed class DatabaseAnalysisStructureTests : IDisposable
{
    private string FilePath { get; set; } = Path.Combine(Path.GetTempPath(), $"DezignBaillies_{Guid.NewGuid():N}.db");
    private TestLogger Logger { get; set; } = new();

    // The analysis must release the file, so this also checks that no connection stays open.
    public void Dispose() => File.Delete(FilePath);

    [Fact]
    public async Task ForeignKeysThatCannotBeResolvedAreIgnoredAndLogged()
    {
        var tables = await AnalyzeAsync("""
            CREATE TABLE Customers (Id INTEGER PRIMARY KEY, Name TEXT);
            CREATE TABLE WithoutKey (Code TEXT);
            CREATE TABLE Orders (
                Id INTEGER PRIMARY KEY,
                CustomerId INTEGER REFERENCES Customers(Id),
                MissingTableId INTEGER REFERENCES Missing(Id),
                MissingColumnId INTEGER REFERENCES Customers(Unknown),
                MissingKeyId INTEGER REFERENCES WithoutKey);
            """);

        Assert.Equal(["Customers", "Orders", "WithoutKey"], tables.Select(table => table.Name));
        var orders = tables[1];
        Assert.Equal(5, orders.Columns.Count);
        var foreignKey = Assert.Single(orders.ForeignKeys);
        Assert.Same(tables[0], foreignKey.ReferencedTable);
        Assert.Equal(("CustomerId", "Id"), GetNames(Assert.Single(foreignKey.ColumnPairs)));
        Assert.Equal(3, Logger.Messages.Count);
        Assert.Contains(Logger.Messages, message => message.Contains("'Orders'") && message.Contains("'Missing'"));
    }

    [Fact]
    public async Task CompositeKeysAndSelfReferencesAreKept()
    {
        var tables = await AnalyzeAsync("""
            CREATE TABLE Lines (
                Number INTEGER, OrderId INTEGER, ParentOrderId INTEGER, ParentNumber INTEGER,
                PRIMARY KEY (OrderId, Number),
                FOREIGN KEY (ParentOrderId, ParentNumber) REFERENCES Lines);
            """);

        var lines = Assert.Single(tables);
        Assert.Equal(["OrderId", "Number"], lines.PrimaryKey!.Columns.Select(column => column.Name));
        var foreignKey = Assert.Single(lines.ForeignKeys);
        Assert.Same(lines, foreignKey.ReferencedTable);
        Assert.Equal([("ParentOrderId", "OrderId"), ("ParentNumber", "Number")], foreignKey.ColumnPairs.Select(GetNames));
        Assert.Empty(Logger.Messages);
    }

    private static (string, string) GetNames((IColumn SourceColumn, IColumn ReferencedColumn) pair) =>
        (pair.SourceColumn.Name, pair.ReferencedColumn.Name);

    private async Task<IList<ITable>> AnalyzeAsync(string sql)
    {
        await using (var connection = new SqliteConnection($"Data Source={FilePath};Pooling=False"))
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        var analysis = new DatabaseAnalysis(new EntityFactory(), Logger);
        var structure = await analysis.ExtractStructureAsync(new ConnectionSettings { DatabaseFilePath = FilePath }.ToJson());
        return Assert.Single(structure.Schemas).Tables;
    }
}
