using System.IO;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Structure;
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
        var tables = await GetTablesAsync("""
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
        var tables = await GetTablesAsync("""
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

    [Fact]
    public async Task ViewsAreReadWithTheirDefinition()
    {
        var structure = await GetStructureAsync("""
            CREATE TABLE Customers (Id INTEGER PRIMARY KEY, Name VARCHAR(50) NOT NULL);
            CREATE VIEW Names (Code, Label, Next) AS SELECT Id, Name, Id + 1 FROM Customers;
            CREATE VIEW [All ' names] AS SELECT * FROM Names;
            """);

        Assert.Equal(["All ' names", "Names"], structure.Views.Select(view => view.Name));
        Assert.Equal("CREATE VIEW Names (Code, Label, Next) AS SELECT Id, Name, Id + 1 FROM Customers", structure.Views[1].Definition);
        // SQLite does not report a type for an expression.
        foreach (var view in structure.Views)
            Assert.Equal([("Code", "INTEGER"), ("Label", "VARCHAR(50)"), ("Next", "")], view.Columns.Select(column => (column.Name, column.DataType)));
        Assert.Equal(["Customers"], structure.Tables.Select(table => table.Name));
        Assert.Empty(structure.Procedures);
        Assert.Empty(Logger.Messages);
    }

    [Fact]
    public async Task BrokenViewsAreKeptWithoutColumnsAndLogged()
    {
        var structure = await GetStructureAsync("""
            CREATE TABLE Customers (Id INTEGER);
            CREATE VIEW First AS SELECT * FROM Missing;
            CREATE VIEW Second AS SELECT Unknown FROM Customers;
            CREATE VIEW Third AS SELECT Id FROM Customers;
            """);

        Assert.Equal([0, 0, 1], structure.Views.Select(view => view.Columns.Count));
        Assert.Equal("CREATE VIEW First AS SELECT * FROM Missing", structure.Views[0].Definition);
        Assert.Equal(2, Logger.Messages.Count);
        Assert.Contains("'First'", Logger.Messages[0]);
        Assert.Contains("'Second'", Logger.Messages[1]);
        Assert.DoesNotContain(Logger.Messages, message => message.Contains("SELECT"));

        Assert.Equal([true, true, false], structure.Views.Select(view => view.Dependencies is null));
        Assert.Contains("Missing", structure.Views[0].DependenciesError);
        Assert.Contains("Unknown", structure.Views[1].DependenciesError);
        Assert.Null(structure.Views[2].DependenciesError);
    }

    [Theory]
    [InlineData("SELECT * FROM A x JOIN B y ON x.Id = y.Id", "A B")]
    [InlineData("SELECT Id FROM a UNION ALL SELECT Id FROM B", "A B")]
    [InlineData("SELECT COUNT(*) FROM A", "A")]
    [InlineData("SELECT 1 FROM A, \"C d.[x]\"", "A C d.[x]")]
    [InlineData("SELECT 1 WHERE EXISTS (SELECT 1 FROM A) AND 2 IN (SELECT Id FROM B)", "A B")]
    [InlineData("SELECT A.Id FROM A LEFT JOIN B ON A.Id = B.Id", "A B")]
    [InlineData("SELECT * FROM Both, \"C d.[x]\"", "A B C d.[x]")]
    [InlineData("SELECT COUNT(*) FROM Counted", "A")]
    [InlineData("WITH B AS (SELECT Id FROM A) SELECT Id FROM B", "A")]
    [InlineData("WITH B AS (SELECT Id FROM A) SELECT 1 FROM B", "A")]
    [InlineData("WITH Both AS (SELECT Id FROM A) SELECT COUNT(*) FROM Both", "A")]
    [InlineData("WITH RECURSIVE N(I) AS (SELECT 1 UNION ALL SELECT I + 1 FROM N WHERE I < (SELECT MAX(Id) FROM A)) SELECT I FROM N", "A")]
    [InlineData("SELECT T FROM F WHERE F MATCH 'word'", "F")]
    [InlineData("SELECT value, name FROM json_each('[1]'), sqlite_schema", "")]
    [InlineData("SELECT 1", "")]
    public async Task ViewGivesTheTablesThatItUsesEvenThroughOtherViews(string sql, string expected)
    {
        var structure = await GetStructureAsync($"""
            CREATE TABLE A (Id INTEGER, Name TEXT);
            CREATE TABLE B (Id INTEGER, Name TEXT);
            CREATE TABLE "C d.[x]" ("we ird" TEXT);
            CREATE VIRTUAL TABLE F USING fts5(T);
            CREATE VIEW Both AS SELECT A.Id FROM A JOIN B ON A.Id = B.Id;
            CREATE VIEW Counted AS SELECT COUNT(*) AS Total FROM A;
            CREATE VIEW "The "" view" AS {sql};
            """);

        var view = structure.Views.Single(view => view.Name == "The \" view");
        Assert.Null(view.DependenciesError);
        Assert.Equal(expected, string.Join(' ', view.Dependencies!.Tables.Select(table => table.Name).Order()));
        Assert.Empty(view.Dependencies.Views);
        Assert.All(view.Dependencies.Tables, table => Assert.Contains(table, structure.Tables));
        Assert.Empty(Logger.Messages);
    }

    [Theory]
    [InlineData("SELECT Name FROM A", "A(Name)")]
    [InlineData("SELECT id + size AS Total FROM a", "A(Id, Size)")]
    [InlineData("SELECT x.Name FROM A x JOIN B y ON y.AId = x.Id WHERE x.Size > 1 GROUP BY x.Name ORDER BY MAX(y.Rank)", "A(Id, Name, Size) B(AId, Rank)")]
    [InlineData("SELECT * FROM A", "A(Id, Name, Size)")]
    [InlineData("SELECT COUNT(*) FROM A", "A()")]
    [InlineData("SELECT Name FROM Everything", "A(Id, Name, Size)")]
    [InlineData("WITH B AS (SELECT Name FROM A) SELECT Name FROM B", "A(Name)")]
    [InlineData("SELECT Name FROM A WHERE EXISTS (SELECT * FROM B WHERE B.AId = A.Id)", "A(Id, Name) B(AId, Rank)")]
    [InlineData("SELECT rowid FROM B", "B()")]
    public async Task ViewGivesTheColumnsThatItUses(string sql, string expected)
    {
        var structure = await GetStructureAsync($"CREATE TABLE A (Id INTEGER PRIMARY KEY, Name TEXT, Size INTEGER); CREATE TABLE B (AId INTEGER, Rank INTEGER); "
            + $"CREATE VIEW Everything AS SELECT * FROM A; CREATE VIEW Tested AS {sql};");

        var dependencies = structure.Views.Single(view => view.Name == "Tested").Dependencies!;
        Assert.Equal(expected, string.Join(' ', dependencies.Tables.OrderBy(table => table.Name)
            .Select(table => $"{table.Name}({string.Join(", ", dependencies.ColumnUsages[table]!.Select(column => column.Name))})")));
    }

    [Theory]
    [InlineData("SELECT Unregistered(Id) FROM A", "Unregistered")]
    [InlineData("SELECT * FROM Loop", "circularly")]
    public async Task ViewThatCannotBeCompiledGivesTheReason(string sql, string reason)
    {
        var structure = await GetStructureAsync($"CREATE TABLE A (Id INTEGER); CREATE VIEW Loop AS {sql};");
        var view = Assert.Single(structure.Views);
        Assert.Null(view.Dependencies);
        Assert.Contains(reason, view.DependenciesError);
        Assert.Contains(reason, Assert.Single(Logger.Messages));
    }

    [Fact]
    public async Task DetailsOfTablesAndViewsAreRead()
    {
        var structure = await GetStructureAsync("""
            CREATE TABLE Parents (Id INTEGER PRIMARY KEY AUTOINCREMENT, Code TEXT NOT NULL, Size INT, CONSTRAINT UQ_Parents UNIQUE (Size, Code));
            CREATE TABLE Children (
                Id INTEGER PRIMARY KEY,
                ParentId INT NOT NULL DEFAULT (1 + 1) REFERENCES Parents ON DELETE CASCADE ON UPDATE SET DEFAULT,
                OtherId INT REFERENCES Parents (Id) ON DELETE RESTRICT ON UPDATE SET NULL,
                Quantity INT DEFAULT 5,
                Twice INT AS (Quantity * 2) STORED,
                Label TEXT UNIQUE);
            CREATE TABLE Pairs (A TEXT, B TEXT, PRIMARY KEY (A, B)) WITHOUT ROWID;
            CREATE UNIQUE INDEX IX_Filtered ON Children (lower(Label) DESC, Quantity) WHERE Quantity > 1;
            CREATE INDEX IX_Plain ON Children (Quantity DESC);
            CREATE VIEW Names AS SELECT Id, Label FROM Children;
            CREATE TRIGGER TR_Update AFTER UPDATE OF Label ON Children BEGIN SELECT 1; END;
            CREATE TRIGGER TR_View INSTEAD OF INSERT ON Names BEGIN SELECT 1; END;
            """);

        Assert.All(structure.Tables, table => Assert.Null(table.SchemaName));
        Assert.All(structure.Views, view => Assert.Null(view.SchemaName));
        var children = structure.Tables[0];
        Assert.Equal([null, "1 + 1", null, "5", null, null], children.Columns.Select(column => column.ColumnDefault));
        Assert.Equal((true, "Quantity * 2"), (children.Columns[4].IsGenerated, children.Columns[4].GenerationExpression));
        Assert.Equal(["Id"], structure.Tables.SelectMany(table => table.Columns).Where(column => column.IsAutoIncrement).Select(column => column.Name));
        Assert.True(structure.Tables.Single(table => table.Name == "Parents").Columns[0].IsAutoIncrement);
        Assert.Equal([(ReferentialActionEnum.Restrict, ReferentialActionEnum.SetNull), (ReferentialActionEnum.Cascade, ReferentialActionEnum.SetDefault)],
            children.ForeignKeys.Select(key => (key.DeleteRule!.Value, key.UpdateRule!.Value)));
        Assert.All(children.ForeignKeys, key => Assert.Contains(key.SpecificDatabaseObjectProperties, property => property.ReplacesName));

        // The internal indexes of the key and of the unique constraint are not in the list.
        Assert.Equal(["Label"], Assert.Single(children.UniqueConstraints).Columns.Select(column => column.Name));
        Assert.Equal(["Size", "Code"], Assert.Single(structure.Tables.Single(table => table.Name == "Parents").UniqueConstraints).Columns.Select(column => column.Name));
        Assert.Equal([("IX_Filtered", true, true), ("IX_Plain", false, false)], children.Indexes.Select(index => (index.Name, index.IsUnique, index.IsFiltered)));
        Assert.Equal([(null, true), ("Quantity", false)], children.Indexes[0].Columns.Select(item => (item.Column?.Name, item.IsDescending)));
        Assert.Equal([("Quantity", true)], children.Indexes[1].Columns.Select(item => (item.Column?.Name, item.IsDescending)));
        Assert.EndsWith("WHERE Quantity > 1", children.Indexes[0].Definition);
        Assert.Empty(structure.Tables.Single(table => table.Name == "Pairs").Indexes);

        var trigger = Assert.Single(children.Triggers);
        Assert.Equal(("TR_Update", TriggerActionTimingEnum.After, true), (trigger.Name, trigger.ActionTiming, trigger.IsEnabled));
        Assert.Equal([TriggerEventEnum.Update], trigger.Events);
        Assert.StartsWith("CREATE TRIGGER TR_Update", trigger.Definition);
        Assert.Equal(TriggerActionTimingEnum.InsteadOf, Assert.Single(Assert.Single(structure.Views).Triggers).ActionTiming);

        Assert.Equal(Enum.GetValues<StructureKindEnum>().Length, structure.Readings.Count);
        Assert.All(structure.Readings.Values, reading => Assert.Equal(ReadingStateEnum.Complete, reading.State));
    }

    [Fact]
    public async Task DetailsThatOnlySqliteHasAreRead()
    {
        var structure = await GetStructureAsync("""
            CREATE TABLE A (Id INTEGER, "check" TEXT COLLATE NOCASE DEFAULT 'CHECK (x)' /* CHECK (y) */ CONSTRAINT [not empty] CHECK ("check" <> ')'),
                Size INT NOT NULL ON CONFLICT IGNORE CONSTRAINT U UNIQUE Check(Size > (0)), Twice AS (Size * 2), Half INT GENERATED ALWAYS AS (Size / 2) STORED,
                BId INT REFERENCES B DEFERRABLE INITIALLY DEFERRED, OtherId INT REFERENCES B (Id) NOT DEFERRABLE INITIALLY DEFERRED,
                PRIMARY KEY (Id) ON CONFLICT REPLACE CONSTRAINT Both CHECK (Id > 0 AND Size IN (1, 2))) WITHOUT ROWID;
            CREATE TABLE B (Id INTEGER PRIMARY KEY, Name TEXT) STRICT;
            ALTER TABLE B ADD COLUMN AId INT REFERENCES A DEFERRABLE INITIALLY DEFERRED;
            CREATE TABLE C AS SELECT * FROM B;
            CREATE VIRTUAL TABLE Notes USING fts5(Title, Body);
            """);

        var tables = structure.Tables;
        Assert.Equal([("not empty", "\"check\" <> ')'"), (null, "Size > (0)"), ("Both", "Id > 0 AND Size IN (1, 2)")],
            tables[0].CheckConstraints.Select(item => (item.Name, item.CheckClause!)));
        Assert.All(tables.Skip(1), table => Assert.Empty(table.CheckConstraints));
        Assert.Equal(["Size * 2", "Size / 2"], tables[0].Columns.Where(column => column.IsGenerated).Select(column => column.GenerationExpression));
        Assert.Equal("""
            A: WITHOUT ROWID=Yes | STRICT=No | ON CONFLICT=REPLACE for PRIMARY KEY
            A.check: Collation=NOCASE
            A.Size: ON CONFLICT=IGNORE for NOT NULL
            A.Twice: Calculation is stored=No
            A.Half: Calculation is stored=Yes
            A OtherId: Can be checked later=No
            A BId: Can be checked later=Yes, at the end of the transaction by default
            B: WITHOUT ROWID=No | STRICT=Yes
            B AId: Can be checked later=Yes, at the end of the transaction by default
            C: WITHOUT ROWID=No | STRICT=No
            Notes: Virtual table=fts5(Title, Body)
            """, string.Join("\n", tables.SelectMany(table => new[] { (Name: table.Name, Item: (ISpecificDetails)table) }
                .Concat(table.Columns.Select(column => (Name: $"{table.Name}.{column.Name}", Item: (ISpecificDetails)column)))
                .Concat(table.ForeignKeys.Select(key => (Name: $"{table.Name} {key.ColumnPairs[0].ReferencingColumn.Name}", Item: (ISpecificDetails)key))))
                .Select(item => (item.Name, Properties: item.Item.SpecificDatabaseObjectProperties.Where(property => !property.ReplacesName).ToList()))
                .Where(item => item.Properties.Count > 0)
                .Select(item => $"{item.Name}: {string.Join(" | ", item.Properties.Select(property => $"{property.Name}={property.Value}"))}")), ignoreLineEndingDifferences: true);
        Assert.All(structure.Readings.Values, reading => Assert.Equal(ReadingStateEnum.Complete, reading.State));
    }

    [Theory]
    [InlineData("CREATE TRIGGER A DELETE ON T", TriggerActionTimingEnum.Before, TriggerEventEnum.Delete)]
    [InlineData("create trigger if not exists main.A before insert on T", TriggerActionTimingEnum.Before, TriggerEventEnum.Insert)]
    [InlineData("CREATE TRIGGER \"after \"\"delete\" /* INSERT */ AFTER -- DELETE\n UPDATE OF Id ON T", TriggerActionTimingEnum.After, TriggerEventEnum.Update)]
    [InlineData("CREATE TRIGGER [insert]AFTER DELETE ON T", TriggerActionTimingEnum.After, TriggerEventEnum.Delete)]
    [InlineData("CREATE TRIGGER 'x y' AFTER INSERT ON T", TriggerActionTimingEnum.After, TriggerEventEnum.Insert)]
    [InlineData("CREATE TRIGGER été$1 AFTER INSERT ON T", TriggerActionTimingEnum.After, TriggerEventEnum.Insert)]
    [InlineData("CREATE TRIGGER After INSERT ON T", TriggerActionTimingEnum.Before, TriggerEventEnum.Insert)]
    public async Task StartOfATriggerIsRecognized(string start, TriggerActionTimingEnum timing, TriggerEventEnum expected)
    {
        // SQLite writes the start of the text again, so the text to read is the saved one.
        var structure = await GetStructureAsync($"CREATE TABLE T (Id INTEGER); {start} BEGIN SELECT 1; END;");
        var trigger = Assert.Single(structure.Tables[0].Triggers);
        Assert.Equal(timing, trigger.ActionTiming);
        Assert.Equal(expected, Assert.Single(trigger.Events));
        Assert.Equal(ReadingStateEnum.Complete, structure.Readings[StructureKindEnum.Triggers].State);
    }

    private static (string, string) GetNames((IColumn ReferencingColumn, IColumn ReferencedColumn) pair) =>
        (pair.ReferencingColumn.Name, pair.ReferencedColumn.Name);

    private async Task<IList<ITable>> GetTablesAsync(string sql) => (await GetStructureAsync(sql)).Tables;

    private async Task<IDatabaseStructure> GetStructureAsync(string sql)
    {
        await using (var connection = new SqliteConnection($"Data Source={FilePath};Pooling=False"))
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        var analysis = new DatabaseAnalysis(new EntityFactory(), Logger);
        return await analysis.GetStructureAsync(new ConnectionSettings { DatabaseFilePath = FilePath }.ToJson());
    }
}
