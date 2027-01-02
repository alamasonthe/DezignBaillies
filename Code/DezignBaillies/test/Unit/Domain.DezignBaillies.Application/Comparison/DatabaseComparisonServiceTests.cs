using System.Text;
using DezignBaillies.Application;
using DezignBaillies.Application.Comparison;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Sql;
using DezignBaillies.Contracts.Structure;
using Xunit;

namespace Unit.Comparison;

[Trait("Nature", "Unit")]
public class DatabaseComparisonServiceTests
{
    private EntityFactory Factory { get; set; } = new();
    private RepositoryStub Repository { get; set; } = new();
    private SyntaxServiceStub Syntaxes { get; set; } = new();

    #region Databases

    [Fact]
    public async Task OnlyTwoAnalyzedDatabasesOfTheSameTypeAreCompared()
    {
        var service = new DatabaseComparisonService(Repository, Syntaxes);
        var (first, second, other, none) = (CreateDatabase(1, "one"), CreateDatabase(2, "one"), CreateDatabase(3, "two"), CreateDatabase(4, null));

        Assert.True(service.CanCompare(first, second));
        Assert.False(service.CanCompare(first, first));
        Assert.False(service.CanCompare(first, other));
        Assert.False(service.CanCompare(none, none));
        Assert.False(service.CanCompare(none, first));

        Repository.Structures[1] = Read([]);
        Assert.Null(await service.CompareAsync(first, second));
    }

    [Fact]
    public async Task IdenticalStructuresHaveNoDifference()
    {
        var result = await CompareAsync(CreateFull(), CreateFull());

        Assert.Empty(result.Differences);
        Assert.Empty(result.UnreadParts);
    }

    #endregion

    #region Unreadable texts

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task UnreadableTextsAreNeitherIdenticalNorDifferentNorInAScript(bool isReferenceUnreadable, bool isComparedUnreadable)
    {
        var (reference, compared) = (CreateFull(), CreateFull());
        foreach (var table in new[] { reference, compared }.Select(structure => structure.Tables[0]))
        {
            var index = Factory.CreateIndex("IX_Text", false, [Factory.CreateIndexColumn(null, "lower(a)", false)]);
            index.Definition = "CREATE INDEX";
            table.Indexes.Add(index);
        }
        if (isReferenceUnreadable)
            HideTexts(reference);
        if (isComparedUnreadable)
            HideTexts(compared);

        var result = await CompareAsync(reference, compared);

        Assert.All(result.Differences, difference => Assert.Equal(DifferenceEnum.NotComparable, difference.State));
        Assert.Equal("AddOrder, CK_Orders, GetText, IX_Text, OrderList, TR_Orders, Total", string.Join(", ", result.Differences.Select(difference => difference.Name).Order(StringComparer.Ordinal)));
        Assert.Equal(8, result.UnreadParts.Count);

        var script = new MigrationService(Syntaxes).WriteScript(CreateDatabase(1, "one"), CreateDatabase(2, "one"), result, result.Differences)!;
        Assert.All(script.Split('\n', StringSplitOptions.RemoveEmptyEntries), line => Assert.StartsWith("-- ", line));
        Assert.Contains("Select Analyze", script);
    }

    // What the application database gives when it was copied from another Windows account.
    private void HideTexts(IDatabaseStructure structure)
    {
        var orders = structure.Tables[0];
        foreach (var column in orders.Columns)
            (column.DefaultExpression, column.ComputedExpression) = (null, null);
        orders.CheckConstraints[0].Expression = null;
        orders.Triggers[0].Definition = null;
        orders.Indexes[^1].Definition = orders.Indexes[^1].Columns[0].Expression = null;
        structure.Views[0].Definition = structure.StoredProcedures[0].Definition = structure.Functions[0].Definition = null;
        structure.TextsError = "Select Analyze to read them again.";
        foreach (var part in new[]
        {
            StructureKindEnum.Views, StructureKindEnum.StoredProcedures, StructureKindEnum.Functions, StructureKindEnum.ColumnDefaults,
            StructureKindEnum.ComputedColumns, StructureKindEnum.CheckConstraints, StructureKindEnum.Indexes, StructureKindEnum.Triggers
        })
            structure.Readings[part] = Factory.CreateStructureReading(ReadingStateEnum.Partial, structure.TextsError);
    }

    #endregion

    #region Names

    [Fact]
    public async Task MissingTableIsOneDifferenceWithItsContent()
    {
        var table = CreateTable("Orders", CreateColumn("Id", "int"), CreateColumn("Note", "text", true));
        table.PrimaryKey = Factory.CreatePrimaryKey("PK_Orders", [table.Columns[0]]);

        var difference = Assert.Single((await CompareAsync(Read([table]), Read([]))).Differences);
        Assert.Equal((DatabaseObjectTypeEnum.Table, "dbo", "Orders", DifferenceEnum.OnlyInReference), (difference.DatabaseObjectType, difference.SchemaName, difference.Name, difference.State));
        Assert.Equal([(DatabaseObjectTypeEnum.Column, "Id"), (DatabaseObjectTypeEnum.Column, "Note"), (DatabaseObjectTypeEnum.PrimaryKey, "PK_Orders")], difference.Parts.Select(part => (part.DatabaseObjectType, part.Name)));
        Assert.Equal([table.Columns[0], table.Columns[1], table.PrimaryKey], difference.Parts.Select(part => part.ReferenceObject));
        Assert.All(difference.Parts, part => Assert.Null(part.ComparedObject));

        difference = Assert.Single((await CompareAsync(Read([]), Read([table]))).Differences);
        Assert.Equal(DifferenceEnum.OnlyInCompared, difference.State);
        Assert.Same(table.Columns[0], difference.Parts[0].ComparedObject);
    }

    [Fact]
    public async Task RenamedTableAndOtherCaseAreTwoDifferences()
    {
        var result = await CompareAsync(Read([CreateTable("Orders")]), Read([CreateTable("ORDERS")]));

        Assert.Equal([DifferenceEnum.OnlyInReference, DifferenceEnum.OnlyInCompared], result.Differences.Select(difference => difference.State));
    }

    [Fact]
    public async Task SameNameInTwoSchemasIsNotTheSameTable()
    {
        var other = Factory.CreateTable("archive", "Orders", [CreateColumn("Id", "int")], null, []);
        var result = await CompareAsync(Read([CreateTable("Orders", CreateColumn("Id", "int")), other]), Read([CreateTable("Orders", CreateColumn("Id", "int"))]));

        Assert.Equal("archive", Assert.Single(result.Differences).SchemaName);
    }

    [Fact]
    public async Task GeneratedNamesAreMatchedByContent()
    {
        ITable Create(string suffix)
        {
            var target = CreateTable("Customers", CreateColumn("Id", "int"));
            var table = CreateTable("Orders", CreateColumn("Id", "int"), CreateColumn("CustomerId", "int"));
            table.PrimaryKey = Factory.CreatePrimaryKey($"PK__Orders__{suffix}", [table.Columns[0]]);
            table.PrimaryKey.IsNameGenerated = true;
            table.ForeignKeys.Add(Factory.CreateForeignKey($"FK__Orders__{suffix}", target, [(table.Columns[1], target.Columns[0])]));
            table.ForeignKeys[0].IsNameGenerated = true;
            table.UniqueConstraints.Add(Factory.CreateUniqueConstraint(null, [table.Columns[1]]));
            table.CheckConstraints.Add(Factory.CreateCheckConstraint($"CK__Orders__{suffix}", suffix == "1" ? "([Id]>(0))" : "( [Id] > (0) )"));
            table.CheckConstraints[0].IsNameGenerated = true;
            return table;
        }

        Assert.Empty((await CompareAsync(Read([Create("1")]), Read([Create("2")]))).Differences);
    }

    [Fact]
    public async Task TableCreatedByTheDatabaseIsMatchedByTheOneItCompletes()
    {
        IList<ITable> Create(string name, string type)
        {
            var history = CreateTable(name, CreateColumn("Id", type));
            history.CreatedFor = "dbo.Orders";
            history.Indexes.Add(Factory.CreateIndex($"ix_{name}", false, [Factory.CreateIndexColumn(history.Columns[0], null, false)]));
            return [CreateTable("Orders", CreateColumn("Id", "int")), history];
        }

        Assert.Empty((await CompareAsync(Read(Create("History_1", "int")), Read(Create("History_2", "int")))).Differences);

        var difference = Assert.Single((await CompareAsync(Read(Create("History_1", "int")), Read(Create("History_2", "bigint")))).Differences);
        Assert.Equal((DatabaseObjectTypeEnum.Column, "Id", "History_1"), (difference.DatabaseObjectType, difference.Name, difference.OwnerName));
    }

    [Fact]
    public async Task SpecificPropertiesOfEachObjectAreCompared()
    {
        var (first, second) = (CreateFull(), CreateFull());
        AddProperties(first, "1");
        AddProperties(second, "1");
        Assert.Empty((await CompareAsync(first, second)).Differences);

        AddProperties(second, "2");
        var differences = (await CompareAsync(first, second)).Differences;
        Assert.Equal([DatabaseObjectTypeEnum.Table, DatabaseObjectTypeEnum.Column, DatabaseObjectTypeEnum.PrimaryKey, DatabaseObjectTypeEnum.ForeignKey, DatabaseObjectTypeEnum.UniqueConstraint, DatabaseObjectTypeEnum.CheckConstraint, DatabaseObjectTypeEnum.Index, DatabaseObjectTypeEnum.Trigger],
            differences.Select(item => item.DatabaseObjectType).Order());
        Assert.All(differences, item => Assert.Equal((ComparedPropertyEnum.Specific, "Detail", "1", "2"), item.Properties.Where(property => property.State == PropertyStateEnum.Different)
            .Select(property => (property.Property, GetSpecific(property.ReferenceItem)?.Name, GetSpecific(property.ReferenceItem)?.Value, GetSpecific(property.ComparedItem)?.Value)).Single()));

        // The property itself can be absent, for example without included column.
        AddProperties(second, null);
        Assert.Equal(8, (await CompareAsync(first, second)).Differences.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SpecificPropertiesThatWereNotReadAreNotDifferent(bool isOldAnalysis)
    {
        var (first, second) = (CreateFull(), CreateFull());
        AddProperties(first, "1");
        if (isOldAnalysis)
            second.Readings.Remove(StructureKindEnum.SpecificProperties);
        else
            second.Readings[StructureKindEnum.SpecificProperties] = Factory.CreateStructureReading(ReadingStateEnum.NotRead, "Not yet.");

        foreach (var result in new[] { await CompareAsync(first, second), await CompareAsync(second, first) })
        {
            Assert.Empty(result.Differences);
            Assert.Equal(StructureKindEnum.SpecificProperties, Assert.Single(result.UnreadParts).Part);
            Assert.Equal(isOldAnalysis, result.IsReferenceOutdated || result.IsComparedOutdated);
        }

        // Another difference of the same object shows the value as unknown.
        second.Tables[0].Indexes[0].IsUnique = true;
        var property = Assert.Single((await CompareAsync(first, second)).Differences).Properties.Single(item => item.Property == ComparedPropertyEnum.Specific);
        Assert.Equal(("1", true, false, PropertyStateEnum.Unknown), (GetSpecific(property.ReferenceItem)?.Value, property.IsReferenceRead, property.IsComparedRead, property.State));
    }

    private void AddProperties(IDatabaseStructure structure, string? value)
    {
        var table = structure.Tables[0];
        ISpecificDetails[] owners = [table, table.PrimaryKey!, table.Columns[0], table.ForeignKeys[0], table.Indexes[0], table.UniqueConstraints[0], table.CheckConstraints[0], table.Triggers[0]];
        foreach (var owner in owners)
            owner.SpecificProperties = value is null ? [] : [Factory.CreateSpecificProperty("Detail", value)];
    }

    private static ISpecificProperty? GetSpecific(object? item) => (ISpecificProperty?)item;

    [Fact]
    public async Task ChosenNameMatchesAGeneratedOneAsAMinorDifferenceOrNot()
    {
        ITable Create(string name, bool isGenerated)
        {
            var table = CreateTable("Orders", CreateColumn("Id", "int"));
            table.UniqueConstraints.Add(Factory.CreateUniqueConstraint(name, [table.Columns[0]]));
            table.UniqueConstraints[0].IsNameGenerated = isGenerated;
            return table;
        }

        var difference = Assert.Single((await CompareAsync(Read([Create("UQ_Orders", false)]), Read([Create("UQ__1", true)]))).Differences);
        Assert.Equal((DifferenceEnum.Different, true, DatabaseObjectTypeEnum.UniqueConstraint, "Orders"), (difference.State, difference.IsMinor, difference.DatabaseObjectType, difference.OwnerName));

        // Two chosen names are two objects.
        Assert.Equal(2, (await CompareAsync(Read([Create("UQ_1", false)]), Read([Create("UQ_2", false)]))).Differences.Count);
    }

    [Fact]
    public async Task UnreadContentWithoutNameCannotBeCompared()
    {
        var table = CreateTable("Orders");
        table.CheckConstraints.Add(Factory.CreateCheckConstraint(null, null));

        var difference = Assert.Single((await CompareAsync(Read([table]), Read([CreateTable("Orders")]))).Differences);
        Assert.Equal((DifferenceEnum.NotComparable, ObstacleEnum.UnknownIdentity, ""), (difference.State, difference.Obstacle, difference.Name));
    }

    #endregion

    #region Details

    [Fact]
    public async Task EachChangedDetailIsFoundOnItsObject()
    {
        var compared = CreateFull();
        var orders = compared.Tables.Single(table => table.Name == "Orders");
        orders.Columns[1].DataType = "bigint";
        orders.Columns[2].IsNullable = false;
        orders.Columns[2].DefaultExpression = "(1)";
        orders.Columns[0].IsAutoIncrement = false;
        orders.Columns[3].ComputedExpression = "[Price]*3";
        orders.ForeignKeys[0].DeleteAction = ReferentialActionEnum.Cascade;
        orders.Indexes[0].IsUnique = true;
        orders.CheckConstraints[0].Expression = "[Price]>1";
        orders.Triggers[0].IsEnabled = false;
        compared.Views[0].Definition = "SELECT 2";
        compared.StoredProcedures[0].Parameters[0].DataType = "bigint";
        compared.Functions[0].Definition = "RETURN 'a  b'";

        var result = await CompareAsync(CreateFull(), compared);

        Assert.Equal(
            [
                "Orders.Id: IsAutoIncrement",
                "Orders.CustomerId: DataType",
                "Orders.Price: IsNullable, DefaultExpression",
                "Orders.Total: ComputedExpression",
                "Orders.FK_Orders: DeleteAction",
                "Orders.IX_Orders: IsUnique",
                "Orders.CK_Orders: Expression",
                "Orders.TR_Orders: IsEnabled",
                ".OrderList: Definition",
                ".AddOrder: Parameter",
                ".GetText: Definition"
            ],
            result.Differences.Select(difference => $"{difference.OwnerName}.{difference.Name}: " + string.Join(", ", difference.Properties
                .Where(property => property.State == PropertyStateEnum.Different)
                .Select(property => property.Property))));
        Assert.Same(orders.Columns[1], result.Differences[1].ComparedObject);
        Assert.All(result.Differences, difference => Assert.False(difference.IsMinor));
    }

    [Fact]
    public async Task LinkToTheSameNameInAnotherSchemaIsDifferent()
    {
        ITable Create(string schema)
        {
            var target = Factory.CreateTable(schema, "Customers", [CreateColumn("Id", "int")], null, []);
            var table = CreateTable("Orders", CreateColumn("CustomerId", "int"));
            table.ForeignKeys.Add(Factory.CreateForeignKey("FK_Orders", target, [(table.Columns[0], target.Columns[0])]));
            return table;
        }

        var property = Assert.Single(Assert.Single((await CompareAsync(Read([Create("dbo")]), Read([Create("archive")]))).Differences).Properties,
            property => property.State == PropertyStateEnum.Different);
        Assert.Equal(ComparedPropertyEnum.ReferencedColumns, property.Property);
    }

    [Fact]
    public async Task ColumnOrderIsMinorAndIgnoresNewColumns()
    {
        var (id, name, note) = (CreateColumn("Id", "int"), CreateColumn("Name", "text"), CreateColumn("Note", "text"));

        // The new column is not another order.
        var difference = Assert.Single((await CompareAsync(Read([CreateTable("Orders", id, name)]), Read([CreateTable("Orders", id, note, name)]))).Differences);
        Assert.Equal((DatabaseObjectTypeEnum.Column, "Note"), (difference.DatabaseObjectType, difference.Name));

        difference = Assert.Single((await CompareAsync(Read([CreateTable("Orders", id, name)]), Read([CreateTable("Orders", name, id)]))).Differences);
        Assert.Equal((DatabaseObjectTypeEnum.Table, true, DifferenceEnum.Different), (difference.DatabaseObjectType, difference.IsMinor, difference.State));
        Assert.Equal(ComparedPropertyEnum.ColumnOrder, Assert.Single(difference.Properties).Property);
    }

    [Fact]
    public async Task TableComesBeforeItsOwnObjects()
    {
        var result = await CompareAsync(
            Read([CreateTable("Orders", CreateColumn("Id", "int"), CreateColumn("Name", "text")), CreateTable("Zones")]),
            Read([CreateTable("Orders", CreateColumn("Name", "text"), CreateColumn("Id", "bigint")), CreateTable("Areas")]));

        Assert.Equal(["Areas", "Orders", "Id", "Zones"], result.Differences.Select(difference => difference.Name));
    }

    #endregion

    #region Unread parts

    [Theory]
    [InlineData(ReadingStateEnum.NotRead, 0)]
    [InlineData(ReadingStateEnum.Partial, 1)]
    public async Task UnreadPartIsNeverMissingNorIdentical(ReadingStateEnum state, int count)
    {
        var table = CreateTable("Orders", CreateColumn("Id", "int"));
        table.Indexes.Add(Factory.CreateIndex("IX_Orders", false, [Factory.CreateIndexColumn(table.Columns[0], null, false)]));
        var compared = Read([CreateTable("Orders", CreateColumn("Id", "int"))]);
        compared.Readings[StructureKindEnum.Indexes] = Factory.CreateStructureReading(state, "Permission needed.");

        var result = await CompareAsync(Read([table]), compared);

        Assert.Equal(count, result.Differences.Count);
        Assert.All(result.Differences, difference => Assert.Equal(DifferenceEnum.NotComparable, difference.State));
        var part = Assert.Single(result.UnreadParts);
        Assert.Equal((StructureKindEnum.Indexes, ReadingStateEnum.Complete), (part.Part, part.Reference.State));
        Assert.Equal((state, "Permission needed.", false), (part.Compared.State, part.Compared.Reason, part.IsComparedOutdated));
    }

    [Fact]
    public async Task PropertyNotReadIsUnknownWithoutADifference()
    {
        var reference = Read([CreateTable("Orders", CreateColumn("Id", "int"))]);
        reference.Tables[0].Columns[0].DefaultExpression = "(0)";
        var compared = Read([CreateTable("Orders", CreateColumn("Id", "bigint"))]);
        compared.Readings[StructureKindEnum.ColumnDefaults] = Factory.CreateStructureReading(ReadingStateEnum.NotRead, null);
        compared.Readings[StructureKindEnum.AutoIncrements] = Factory.CreateStructureReading(ReadingStateEnum.NotRead, null);

        // Listed for its type only.
        var difference = Assert.Single((await CompareAsync(reference, compared)).Differences);
        Assert.Equal(ComparedPropertyEnum.DataType, Assert.Single(difference.Properties, property => property.State == PropertyStateEnum.Different).Property);
        Assert.All(difference.Properties.Where(property => property.Property is ComparedPropertyEnum.DefaultExpression or ComparedPropertyEnum.IsAutoIncrement), property =>
            Assert.Equal((PropertyStateEnum.Unknown, false), (property.State, property.IsComparedRead)));
    }

    [Fact]
    public async Task OldAnalysisDoesNotMakeObjectsMissing()
    {
        var old = Read([CreateTable("Orders")]);
        old.Readings.Clear();

        var result = await CompareAsync(Read([CreateTable("Orders"), CreateTable("Zones")]), old);

        Assert.Equal((DifferenceEnum.NotComparable, ObstacleEnum.OutdatedAnalysis), (Assert.Single(result.Differences).State, result.Differences[0].Obstacle));
        Assert.All(result.UnreadParts, part => Assert.Equal((false, true), (part.IsReferenceOutdated, part.IsComparedOutdated)));
        Assert.Equal(Enum.GetValues<StructureKindEnum>().Length, result.UnreadParts.Count);
        Assert.Equal((false, true), (result.IsReferenceOutdated, result.IsComparedOutdated));

        // A part that the database type cannot read is not an old analysis.
        old = Read([CreateTable("Orders")]);
        old.Readings[StructureKindEnum.SpecificObjects] = Factory.CreateStructureReading(ReadingStateEnum.NotRead, "Not available.");
        Assert.False((await CompareAsync(old, old)).IsReferenceOutdated);
    }

    [Fact]
    public async Task HiddenTextCannotBeCompared()
    {
        var view = Factory.CreateView("dbo", "Secret", [CreateColumn("Id", "int")], null);
        var hidden = Factory.CreateView("dbo", "Secret", [CreateColumn("Id", "int")], null);

        var difference = Assert.Single((await CompareAsync(Read([], [view]), Read([], [hidden]))).Differences);
        Assert.Equal((DifferenceEnum.NotComparable, ObstacleEnum.UnreadableContent), (difference.State, difference.Obstacle));

        // The columns still tell that they are not the same.
        hidden.Columns[0].DataType = "bigint";
        difference = Assert.Single((await CompareAsync(Read([], [view]), Read([], [hidden]))).Differences);
        Assert.Equal(DifferenceEnum.Different, difference.State);
    }

    #endregion

    #region Texts

    [Theory]
    [InlineData("SELECT  a,b\r\nFROM t", "SELECT a , b FROM t\n", true)]
    [InlineData("SELECT ab", "SELECT a b", false)]
    [InlineData("SELECT a", "select a", false)]
    [InlineData("SELECT 'a  b'", "SELECT 'a b'", false)]
    [InlineData("SELECT 'it''s  ' + a", "SELECT 'it''s  '+a", true)]
    [InlineData("SELECT [a  b]", "SELECT [a b]", false)]
    [InlineData("SELECT a -- b\n, c", "SELECT a -- b, c", false)]
    [InlineData("SELECT /* a  b */ c", "SELECT /* a b */  c", true)]
    [InlineData("SELECT /* a /* b */ 'c  d' */ e", "SELECT /* a /* b */ 'c d' */ e", true)]
    public async Task SpacingDoesNotMatterOutsideStringsAndNames(string first, string second, bool areEqual) =>
        Assert.Equal(areEqual, await AreEqualAsync(first, second));

    [Theory]
    [InlineData("$f$ SELECT  1 $f$", "$f$ SELECT 1 $f$", false)]
    [InlineData("$code$ SELECT  1 $code$", "$code$ SELECT 1 $code$", true)]
    [InlineData("$code$ SELECT 'a  b' $code$", "$code$ SELECT 'a b' $code$", false)]
    [InlineData("$code$ SELECT", "$code$   SELECT", true)]
    [InlineData("E'a\\'  b'", "E'a\\' b'", false)]
    public async Task DialectTellsWhatIsCode(string first, string second, bool areEqual) =>
        Assert.Equal(areEqual, await AreEqualAsync(first, second));

    [Fact]
    public async Task WithoutDialectOnlyTheEndsOfTheLinesAreIgnored()
    {
        Syntaxes.Syntax = null;
        Assert.True(await AreEqualAsync("SELECT 1  \r\nFROM t\r\n", "SELECT 1\nFROM t"));
        Assert.False(await AreEqualAsync("SELECT  1", "SELECT 1"));
    }

    private async Task<bool> AreEqualAsync(string first, string second)
    {
        IDatabaseStructure Create(string text) => Read([], null, null, [Factory.CreateFunction("dbo", "GetText", text)]);
        return (await CompareAsync(Create(first), Create(second))).Differences.Count == 0;
    }

    [Fact]
    public void ChangedLinesFaceEachOther()
    {
        Assert.Equal(
            [("a", "a", false), ("b", "x", true), ("c", "c", false), (null, "d", true), ("e", "  e", false)],
            CompareLines("a\r\nb\r\nc\r\ne", "a\nx\nc\nd\n  e", PropertyStateEnum.Different));
        Assert.Equal([("a", null, true)], CompareLines("a", null, PropertyStateEnum.Different));

        // An empty line keeps its place, without a mark.
        Assert.Equal([("", null, false), ("a", "b", true)], CompareLines("\na", "b", PropertyStateEnum.Different));

        // The same text on other lines.
        Assert.All(CompareLines("a b", "a\nb", PropertyStateEnum.Same), line => Assert.False(line.IsDifferent));

        // Only the spacing in a string changed.
        Assert.Equal([("'a b'", "'a  b'", true)], CompareLines("'a b'", "'a  b'", PropertyStateEnum.Different));
    }

    [Fact]
    public void VeryLongTextsAreStillCompared()
    {
        string Create(string prefix) => string.Join('\n', Enumerable.Range(0, 6000).Select(index => $"{prefix}{index}").Prepend("start").Append("end"));

        var lines = CompareLines(Create("a"), Create("b"), PropertyStateEnum.Different);

        Assert.Equal((6002, 6000), (lines.Count, lines.Count(line => line.IsDifferent)));
    }

    private IList<(string? ReferenceLine, string? ComparedLine, bool IsDifferent)> CompareLines(string? first, string? second, PropertyStateEnum state) =>
        new DatabaseComparisonService(Repository, Syntaxes).CompareLines(first, second, state);

    #endregion

    #region Data

    #region Specific objects

    [Fact]
    public async Task ObjectsOfAnyKindAreCompared()
    {
        var result = await CompareAsync(ReadSpecific("Alias", "Aliases", CreateSpecific("Same", "1"), CreateSpecific("Changed", "1"), CreateSpecific("Old", "1")),
            ReadSpecific("Alias", "Aliases", CreateSpecific("Same", "1"), CreateSpecific("Changed", "2"), CreateSpecific("New", "1")));

        Assert.Equal([("Changed", DifferenceEnum.Different), ("New", DifferenceEnum.OnlyInCompared), ("Old", DifferenceEnum.OnlyInReference)],
            result.Differences.Select(difference => (difference.Name, difference.State)));
        Assert.All(result.Differences, difference => Assert.Equal((DatabaseObjectTypeEnum.Specific, "Alias", "Aliases", "dbo"), (difference.DatabaseObjectType, difference.SpecificKind?.Name, difference.SpecificKind?.PluralName, difference.SchemaName)));
        Assert.Equal(("1", "2"), (GetSpecific(result.Differences[0].Properties[0].ReferenceItem)?.Value, GetSpecific(result.Differences[0].Properties[0].ComparedItem)?.Value));
        Assert.Empty(result.UnreadParts);
    }

    [Fact]
    public async Task MinorSqlAndHiddenPropertiesFollowTheirOwnRules()
    {
        var (first, second) = (CreateSpecific("Minor", "1"), CreateSpecific("Minor", "2"));
        first.Properties[0].IsMinor = second.Properties[0].IsMinor = true;
        var (spaced, other) = (CreateSpecific("Sql", "a  =  b"), CreateSpecific("Sql", "a = b"));
        spaced.Properties[0].IsSql = other.Properties[0].IsSql = true;
        var (hidden, shown) = (CreateSpecific("Hidden", "1"), CreateSpecific("Hidden", "1"));
        hidden.IsDefinitionReadable = false;
        shown.Definition = "CREATE";

        var result = await CompareAsync(ReadSpecific("Alias", "Aliases", first, spaced, hidden), ReadSpecific("Alias", "Aliases", second, other, shown));

        Assert.Equal([("Hidden", DifferenceEnum.NotComparable, false), ("Minor", DifferenceEnum.Different, true)],
            result.Differences.Select(difference => (difference.Name, difference.State, difference.IsMinor)));
    }

    [Fact]
    public async Task ObjectOfATableIsShownWithItsTable()
    {
        var (table, same) = (CreateTable("Orders"), CreateTable("Orders"));
        var rule = CreateSpecific("Rule", "1");
        rule.Table = table;
        var structure = ReadSpecific("Alias", "Aliases", rule);
        structure.Tables.Add(table);
        var other = ReadSpecific("Alias", "Aliases");
        other.Tables.Add(same);

        var difference = Assert.Single((await CompareAsync(structure, other)).Differences);
        Assert.Equal(("Alias", "Rule", DatabaseObjectTypeEnum.Table, "Orders", DifferenceEnum.OnlyInReference),
            (difference.SpecificKind?.Name, difference.Name, difference.OwnerType, difference.OwnerName, difference.State));
    }

    [Fact]
    public async Task KindThatWasNotReadIsNeverMissing()
    {
        var known = ReadSpecific("Alias", "Aliases", CreateSpecific("Old", "1"));

        // The other analysis does not know this kind.
        var result = await CompareAsync(known, Read([]));
        Assert.Empty(result.Differences);
        Assert.Equal("Aliases", Assert.Single(result.UnreadParts).SpecificKind?.PluralName);

        // The other analysis knows no kind at all: one line is enough.
        var old = Read([]);
        old.Readings.Remove(StructureKindEnum.SpecificObjects);
        result = await CompareAsync(known, old);
        Assert.Empty(result.Differences);
        Assert.Equal((StructureKindEnum.SpecificObjects, null), (Assert.Single(result.UnreadParts).Part, result.UnreadParts[0].SpecificKind));

        // The other analysis may have missed some of them.
        var partial = ReadSpecific("Alias", "Aliases");
        partial.SpecificKinds[0].Reading = Factory.CreateStructureReading(ReadingStateEnum.Partial, "Permission needed.");
        result = await CompareAsync(known, partial);
        Assert.Equal(DifferenceEnum.NotComparable, Assert.Single(result.Differences).State);
        Assert.Equal((ObstacleEnum.PartialReading, "Permission needed."), (result.Differences[0].Obstacle, result.Differences[0].ReadingReason));
    }

    private ISpecificObject CreateSpecific(string name, string value) =>
        Factory.CreateSpecificObject("dbo", name, [Factory.CreateSpecificProperty("Value", value)], null);

    private IDatabaseStructure ReadSpecific(string name, string pluralName, params ISpecificObject[] objects)
    {
        var structure = Read(new List<ITable>());
        structure.SpecificKinds.Add(Factory.CreateSpecificKind(name, pluralName, Factory.CreateStructureReading(ReadingStateEnum.Complete, null), objects));
        return structure;
    }

    #endregion

    private async Task<IDatabaseComparison> CompareAsync(IDatabaseStructure reference, IDatabaseStructure compared)
    {
        (Repository.Structures[1], Repository.Structures[2]) = (reference, compared);
        var result = await new DatabaseComparisonService(Repository, Syntaxes).CompareAsync(CreateDatabase(1, "one"), CreateDatabase(2, "one"));
        Assert.NotNull(result);
        return result;
    }

    private IDatabase CreateDatabase(int id, string? type) =>
        Factory.CreateDatabase(id, $"Database {id}", null, type is null ? null : Factory.CreateConnectionSettings(type, "{}"), null);

    private IDatabaseStructure Read(IList<ITable> tables, IList<IView>? views = null, IList<IStoredProcedure>? procedures = null, IList<IFunction>? functions = null)
    {
        var structure = Factory.CreateDatabaseStructure(tables, views ?? [], procedures ?? [], functions ?? []);
        foreach (var part in Enum.GetValues<StructureKindEnum>())
            structure.Readings[part] = Factory.CreateStructureReading(ReadingStateEnum.Complete, null);
        return structure;
    }

    private IColumn CreateColumn(string name, string type, bool isNullable = false) => Factory.CreateColumn(name, type, isNullable);

    private ITable CreateTable(string name, params IColumn[] columns) => Factory.CreateTable("dbo", name, columns, null, []);

    // One object of each kind.
    private IDatabaseStructure CreateFull()
    {
        var customers = CreateTable("Customers", CreateColumn("Id", "int"));
        var orders = CreateTable("Orders", CreateColumn("Id", "int"), CreateColumn("CustomerId", "int"), CreateColumn("Price", "money", true), CreateColumn("Total", "money"));
        orders.Columns[0].IsAutoIncrement = true;
        orders.Columns[2].DefaultExpression = "(0)";
        orders.Columns[3].IsComputed = true;
        orders.Columns[3].ComputedExpression = "[Price]*2";
        orders.PrimaryKey = Factory.CreatePrimaryKey("PK_Orders", [orders.Columns[0]]);
        orders.ForeignKeys.Add(Factory.CreateForeignKey("FK_Orders", customers, [(orders.Columns[1], customers.Columns[0])]));
        orders.ForeignKeys[0].DeleteAction = ReferentialActionEnum.NoAction;
        orders.UniqueConstraints.Add(Factory.CreateUniqueConstraint("UQ_Orders", [orders.Columns[1]]));
        orders.CheckConstraints.Add(Factory.CreateCheckConstraint("CK_Orders", "[Price]>0"));
        orders.Indexes.Add(Factory.CreateIndex("IX_Orders", false, [Factory.CreateIndexColumn(orders.Columns[2], null, true)]));
        orders.Triggers.Add(Factory.CreateTrigger("TR_Orders", TriggerTimingEnum.After, [TriggerEventEnum.Insert], "CREATE TRIGGER"));
        orders.Triggers[0].IsEnabled = true;
        return Read([orders, customers], [Factory.CreateView("dbo", "OrderList", [CreateColumn("Id", "int")], "SELECT 1")],
            [Factory.CreateStoredProcedure("dbo", "AddOrder", [Factory.CreateProcedureParameter("@Id", "int", ParameterDirectionEnum.Input)], "SELECT 1")],
            [Factory.CreateFunction("dbo", "GetText", "RETURN 'a b'")]);
    }

    private class SyntaxServiceStub : ISqlSyntaxService
    {
        public ISqlSyntax? Syntax { get; set; } = new SyntaxStub();

        public ISqlSyntax? GetSyntax(IDatabase database) => Syntax;
    }

    private class SpanStub : ISqlSpan
    {
        public SqlSpanEnum Kind { get; set; }
        public required string Start { get; set; }
        public string? End { get; set; }
        public bool IsEndEscapedByDoubling { get; set; }
        public char? EscapeCharacter { get; set; }
        public bool IsTagged { get; set; }
        public bool IsNested { get; set; }
    }

    private class SyntaxStub : ISqlSyntax
    {
        public IList<string> Keywords { get; set; } = [];
        public IList<string> Types { get; set; } = [];
        public IList<string> Functions { get; set; } = [];
        public IList<ISqlSpan> Spans { get; set; } =
        [
            new SpanStub { Kind = SqlSpanEnum.Comment, Start = "--" },
            new SpanStub { Kind = SqlSpanEnum.Comment, Start = "/*", End = "*/", IsNested = true },
            new SpanStub { Kind = SqlSpanEnum.Code, Start = "$code$", End = "$code$" },
            new SpanStub { Kind = SqlSpanEnum.Text, Start = "$$", End = "$$", IsTagged = true },
            new SpanStub { Kind = SqlSpanEnum.Text, Start = "'", End = "'", IsEndEscapedByDoubling = true },
            new SpanStub { Kind = SqlSpanEnum.Text, Start = "E'", End = "'", EscapeCharacter = '\\' },
            new SpanStub { Kind = SqlSpanEnum.Name, Start = "[", End = "]", IsEndEscapedByDoubling = true }
        ];
        public string VariablePrefixes { get; set; } = "@";
        public string NameCharacters { get; set; } = "_$";
        public Encoding ScriptEncoding { get; set; } = new UTF8Encoding(false);

        public IList<ISqlError>? Check(string script) => null;
        public string? WriteMigration(IMigration migration) => null;
        public string? WriteTableCreation(ITable table, IDatabaseStructure structure) => null;
        public string? WriteFirstRowsQuery(string? schemaName, string name, int rowCount) => null;
    }

    private class RepositoryStub : IDatabaseStructureRepository
    {
        public IDictionary<int, IDatabaseStructure> Structures { get; set; } = new Dictionary<int, IDatabaseStructure>();

        public Task<IDatabaseStructure?> GetAsync(int databaseId) => Task.FromResult(Structures.TryGetValue(databaseId, out var structure) ? structure : null);
        public Task SaveAsync(IDatabase database, IDatabaseStructure structure, DateTimeOffset analyzedAt, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IDictionary<int, int>> GetTableCountsAsync() => throw new NotSupportedException();
    }

    #endregion
}
