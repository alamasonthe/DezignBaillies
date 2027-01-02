using System.Text;
using Bootstrap;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Modules;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PersistenceSqlite.EF;
using TextProtectionDpapi;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public sealed class SqlTextProtectionTests : IDisposable
{
    private string Folder { get; set; } = Path.Combine(Path.GetTempPath(), $"DezignBaillies_{Guid.NewGuid():N}");
    private string DatabasePath => Path.Combine(Folder, "application.db");
    private TestProtection Protection { get; set; } = new();
    private TestLogger Logger { get; set; } = new();
    private ServiceProvider Services { get; set; }
    private IDatabaseStructureRepository Structures => Services.GetRequiredService<IDatabaseStructureRepository>();
    private IEntityFactory Factory => Services.GetRequiredService<IEntityFactory>();

    public SqlTextProtectionTests()
    {
        Directory.CreateDirectory(Folder);
        var services = new ServiceCollection().Initialize(InterfaceTypeEnum.Wpf);
        services.AddSingleton<ISettingsRepository>(new TestSettings { DatabasePath = DatabasePath });
        services.AddSingleton<ILogger>(Logger);
        services.AddSingleton<ITextProtection>(Protection);
        Services = services.BuildServiceProvider();
    }

    public void Dispose()
    {
        Services.Dispose();
        Directory.Delete(Folder, true);
    }

    [Fact]
    public async Task NoSqlTextIsReadableInTheFileAndAllComeBack()
    {
        var structure = CreateStructure();
        var texts = GetTexts(structure);
        Assert.Equal(22, texts.Count(text => text?.Contains("Secret") == true));

        var database = await SaveAsync(structure);

        Assert.Empty(FindTexts("Secret"));
        Assert.NotEmpty(FindTexts("Orders"));
        var saved = (await Structures.GetAsync(database.Id!.Value))!;
        Assert.Equal(texts, GetTexts(saved));
        Assert.Null(saved.TextsError);

        // An empty text is not a missing text.
        Assert.Equal(["", null], saved.Schemas[0].Functions.Skip(1).Select(function => function.Definition));
    }

    [Fact]
    public async Task UnreadableTextsAreReportedUntilTheNextAnalysis()
    {
        var database = await SaveAsync(CreateStructure());
        Protection.IsOtherAccount = true;

        var saved = (await Structures.GetAsync(database.Id!.Value))!;

        Assert.All(GetTexts(saved), text => Assert.True(string.IsNullOrEmpty(text)));
        Assert.Contains("Select Analyze", saved.TextsError);
        Assert.Equal(["Id", "Total"], saved.Schemas[0].Tables[0].Columns.Select(column => column.Name));
        StructureKindEnum[] complete = [StructureKindEnum.Tables, StructureKindEnum.AutoIncrements, StructureKindEnum.ForeignKeyRules,
            StructureKindEnum.UniqueConstraints, StructureKindEnum.SpecificObjects];
        Assert.Equal(complete, saved.Readings.Where(item => item.Value.State == ReadingStateEnum.Complete).Select(item => item.Key));
        Assert.All(saved.Readings.Where(item => !complete.Contains(item.Key)), item => Assert.Contains(saved.TextsError!, item.Value.Reason));
        Assert.Equal(ReadingStateEnum.Partial, saved.SpecificKinds[0].Reading.State);
        Assert.False(saved.SpecificKinds[0].Objects[0].IsDefinitionReadable);
        Assert.False(saved.SpecificKinds[0].Objects[0].Properties[0].IsReadable);

        // The new analysis has a new key, which this account can read.
        Protection.IsOtherAccount = false;
        await Structures.SaveAsync(database, CreateStructure(), DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
        Assert.Null((await Structures.GetAsync(database.Id!.Value))!.TextsError);
    }

    [Theory]
    [InlineData("damaged")]
    [InlineData("AAAA")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task DamagedTextIsNeverShown(string text)
    {
        var database = await SaveAsync(CreateStructure());
        Read($"UPDATE Views SET Definition = '{text}'");

        var saved = (await Structures.GetAsync(database.Id!.Value))!;

        Assert.Null(saved.Schemas[0].Views[0].Definition);
        Assert.NotNull(saved.TextsError);
        Assert.Equal("Secret function", saved.Schemas[0].Functions[0].Definition);
        Assert.Equal(ReadingStateEnum.Complete, saved.Readings[StructureKindEnum.Functions].State);
    }

    [Fact]
    public async Task ClearTextsOfThePreviousVersionAreRemovedFromTheFile()
    {
        await CreatePreviousVersionAsync();
        Assert.NotEmpty(FindTexts("Secret"));
        Assert.NotEmpty(FindTexts("Deleted"));

        Assert.Null(await PrepareAsync());

        Assert.Empty(FindTexts("Secret"));
        Assert.Empty(FindTexts("Deleted"));
        Assert.Equal([DatabasePath, Assert.Single(GetCopies())], Directory.GetFiles(Folder).Order());
        Assert.NotEqual(Read("SELECT ProtectedTextKey FROM Databases WHERE Id = 1"), Read("SELECT ProtectedTextKey FROM Databases WHERE Id = 2"));
        foreach (var id in new[] { 1, 2 })
        {
            var saved = (await Structures.GetAsync(id))!;
            Assert.Null(saved.TextsError);
            Assert.Equal($"Secret default {id}", saved.Schemas[0].Tables[0].Columns[0].DefaultExpression);
            Assert.Equal([$"Secret property {id}", null], saved.Schemas[0].Tables[0].Columns[0].SpecificProperties.Select(property => property.Value));
            Assert.Equal($"Secret view {id}", saved.Schemas[0].Views[0].Definition);
            var item = saved.SpecificKinds[0].Objects[0];
            Assert.Equal(($"Secret object {id}", $"Secret condition {id}"), (item.Definition, item.Properties[0].Value));
        }
        Assert.DoesNotContain(Logger.Messages, message => message.Contains("Secret"));

        // The next start has nothing to do.
        var before = await File.ReadAllBytesAsync(DatabasePath, TestContext.Current.CancellationToken);
        Assert.Null(await PrepareAsync());
        Assert.Equal(before, await File.ReadAllBytesAsync(DatabasePath, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task InterruptedConversionContinuesAtTheNextStart()
    {
        await CreatePreviousVersionAsync();
        Protection.RemainingCount = 1;

        Assert.Contains("could not be opened", await PrepareAsync());

        // The first database is converted, and the second one has not changed at all.
        Assert.Equal(1L, Read("SELECT COUNT(*) FROM Databases WHERE ProtectedTextKey IS NOT NULL"));
        Assert.Equal(1L, Read("SELECT COUNT(*) FROM Views WHERE Definition LIKE 'Secret view%'"));
        Assert.Equal(1L, Read("SELECT COUNT(*) FROM Columns WHERE DefaultExpression LIKE 'Secret default%'"));

        Protection.RemainingCount = null;
        Assert.Null(await PrepareAsync());

        Assert.Empty(FindTexts("Secret"));
        foreach (var id in new[] { 1, 2 })
            Assert.Equal($"Secret view {id}", (await Structures.GetAsync(id))!.Schemas[0].Views[0].Definition);
        Assert.Single(GetCopies());
    }

    [Fact]
    public async Task FileUsedByAnotherProgramIsCleanedAtTheNextStart()
    {
        await CreatePreviousVersionAsync();
        await using (var other = new SqliteConnection($"Data Source={DatabasePath};Pooling=False"))
        {
            await other.OpenAsync(TestContext.Current.CancellationToken);
            await using var reading = other.BeginTransaction(deferred: true);
            await using var command = other.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM Databases";
            await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);

            // The application works all the same.
            Assert.Null(await PrepareAsync());
            Assert.Equal("Secret view 1", (await Structures.GetAsync(1))!.Schemas[0].Views[0].Definition);
        }
        Assert.Single(Logger.Messages, message => message.Contains("next start"));

        Assert.Null(await PrepareAsync());
        Assert.Empty(FindTexts("Secret"));
        Assert.Empty(FindTexts("Deleted"));
    }

    #region Data

    private async Task<IDatabase> SaveAsync(IDatabaseStructure structure)
    {
        Assert.Null(await PrepareAsync());
        var database = Factory.CreateDatabase(null, "Sales", null, null, null);
        Assert.True(await Services.GetRequiredService<IDatabaseRepository>().AddAsync(database));
        await Structures.SaveAsync(database, structure, DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
        return database;
    }

    // One text in each place that can contain SQL.
    private IDatabaseStructure CreateStructure()
    {
        var columns = new[] { Factory.CreateColumn("Id", "int", false), Factory.CreateColumn("Total", "int", false) };
        columns[0].DefaultExpression = "Secret default";
        columns[1].IsComputed = true;
        columns[1].ComputedExpression = "Secret calculation";
        var table = Factory.CreateTable("dbo", "Orders", columns, Factory.CreatePrimaryKey("PK", [columns[0]]), []);
        table.ForeignKeys.Add(Factory.CreateForeignKey("FK", table, [(columns[1], columns[0])]));
        table.UniqueConstraints = [Factory.CreateUniqueConstraint("UQ", [columns[1]])];
        table.CheckConstraints = [Factory.CreateCheckConstraint("CK", "Secret condition")];
        table.Triggers = [Factory.CreateTrigger("TR", TriggerTimingEnum.After, [TriggerEventEnum.Insert], "Secret trigger")];
        var index = Factory.CreateIndex("IX", false, [Factory.CreateIndexColumn(null, "Secret expression", false)]);
        (index.IsFiltered, index.FilterExpression, index.Definition) = (true, "Secret filter", "Secret index");
        table.Indexes = [index];
        ISpecificDetails[] owners = [table, table.PrimaryKey!, columns[0], table.ForeignKeys[0], index, table.UniqueConstraints[0], table.CheckConstraints[0], table.Triggers[0]];
        foreach (var (position, owner) in owners.Index())
            owner.SpecificProperties = [Factory.CreateSpecificProperty("Detail", $"Secret property {position}")];

        var view = Factory.CreateView("dbo", "Totals", [], "Secret view");
        view.DependenciesError = "Secret error";
        view.Triggers.Add(Factory.CreateTrigger("TR", TriggerTimingEnum.InsteadOf, [TriggerEventEnum.Insert], "Secret view trigger"));
        var procedure = Factory.CreateStoredProcedure("dbo", "Refresh", [], "Secret procédure");
        var functions = new[] { "Secret function", "", null }.Select((text, position) => Factory.CreateFunction("dbo", $"F{position}", text)).ToList();
        var structure = Factory.CreateDatabaseStructure([Factory.CreateSchema(null, "dbo", [table], [view], [procedure], functions)]);
        foreach (var kind in Enum.GetValues<StructureKindEnum>())
            structure.Readings.Add(kind, Factory.CreateStructureReading(ReadingStateEnum.Complete, null));
        structure.SpecificKinds = [Factory.CreateSpecificKind("Rule", "Rules", Factory.CreateStructureReading(ReadingStateEnum.Complete, null),
            [Factory.CreateSpecificObject("dbo", "Rule", [Factory.CreateSpecificProperty("Condition", "Secret rule condition")], "Secret rule")])];
        return structure;
    }

    private static IList<string?> GetTexts(IDatabaseStructure structure)
    {
        var (table, view) = (structure.Schemas[0].Tables[0], structure.Schemas[0].Views[0]);
        var index = table.Indexes[0];
        ISpecificDetails[] owners = [table, table.PrimaryKey!, table.Columns[0], table.ForeignKeys[0], index, table.UniqueConstraints[0], table.CheckConstraints[0], table.Triggers[0]];
        var rule = structure.SpecificKinds[0].Objects[0];
        return
        [
            table.Columns[0].DefaultExpression, table.Columns[1].ComputedExpression, table.CheckConstraints[0].Expression, table.Triggers[0].Definition,
            index.Columns[0].Expression, index.FilterExpression, index.Definition, .. owners.Select(owner => owner.SpecificProperties[0].Value),
            view.Definition, view.DependenciesError, view.Triggers[0].Definition, structure.Schemas[0].StoredProcedures[0].Definition,
            .. structure.Schemas[0].Functions.Select(function => function.Definition), rule.Properties[0].Value, rule.Definition
        ];
    }

    // Two databases analyzed by the previous version, and texts that an older analysis left in the free space.
    private async Task CreatePreviousVersionAsync()
    {
        await using (var context = new ApplicationDbContext(new DbContextOptionsBuilder()
            .UseSqlite(ApplicationDbContext.GetConnectionString(DatabasePath)).Options))
        {
            await context.Database.MigrateAsync("20261229225657_AddDisplaySettings", TestContext.Current.CancellationToken);
        }
        Read("PRAGMA secure_delete = OFF; INSERT INTO DisplayModels (Id, Name) VALUES (1, 'First'), (2, 'Second');");
        foreach (var id in new[] { 1, 2 })
        {
            Read($$"""
                INSERT INTO Databases (Id, Name, IsAnalyzed, OwnDisplayModelId, DisplayModelId) VALUES ({{id}}, 'Sales {{id}}', 1, {{id}}, {{id}});
                INSERT INTO Schemas (Id, DatabaseId, Position, Name) VALUES ({{id}}, {{id}}, 0, 'dbo');
                INSERT INTO Tables (Id, SchemaId, Position, Name, SpecificProperties, PrimaryKeyProperties) VALUES ({{id}}, {{id}}, 0, 'Orders', '[]', '[]');
                INSERT INTO Columns (TableId, Position, Name, DataType, IsNullable, IsComputed, IsAutoIncrement, DefaultExpression, SpecificProperties)
                VALUES ({{id}}, 0, 'Id', 'int', 0, 0, 0, 'Secret default {{id}}',
                    '[{"Name":"Detail","Value":"Secret property {{id}}","IsReadable":true,"IsSql":true,"IsMinor":false},{"Name":"Hidden","Value":null,"IsReadable":false,"IsSql":false,"IsMinor":false}]');
                INSERT INTO Views (SchemaId, Position, Name, AreDependenciesKnown, Definition) VALUES ({{id}}, 0, 'Totals', 0, 'Secret view {{id}}');
                INSERT INTO SpecificKinds (Id, DatabaseId, Position, Name, PluralName, State) VALUES ({{id}}, {{id}}, 0, 'Rule', 'Rules', 'Complete');
                INSERT INTO SpecificObjects (SpecificKindId, Position, SchemaName, Name, IsDefinitionReadable, Definition, Properties)
                VALUES ({{id}}, 0, 'dbo', 'Rule', 1, 'Secret object {{id}}', '[{"Name":"Condition","Value":"Secret condition {{id}}","IsReadable":true,"IsSql":true,"IsMinor":false}]');
                """);
        }
        Read($"PRAGMA secure_delete = OFF; INSERT INTO Functions (SchemaId, Position, Name, AreDependenciesKnown, Definition) VALUES (1, 0, 'Old', 0, '{string.Concat(Enumerable.Repeat("Deleted text ", 2000))}');");
        Read("PRAGMA secure_delete = OFF; DELETE FROM Functions;");
    }

    #endregion

    private Task<string?> PrepareAsync() => Services.GetRequiredService<IApplicationStorage>().PrepareAsync();

    private string[] GetCopies() => Directory.GetFiles(Folder, "*.bak");

    // In the database and in the files that SQLite may leave beside it, but not in the copies made before an update.
    private IList<string> FindTexts(string text) => Directory.GetFiles(Folder).Except(GetCopies())
        .Where(path => new[] { Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode }
            .Any(encoding => File.ReadAllBytes(path).AsSpan().IndexOf(encoding.GetBytes(text)) >= 0))
        .ToList();

    private object? Read(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    // Can behave like another Windows account, or fail after some texts.
    private sealed class TestProtection : ITextProtection
    {
        private TextProtection _protection = new();

        public bool IsOtherAccount { get; set; }
        public int? RemainingCount { get; set; }

        public string Protect(string text)
        {
            if (RemainingCount-- == 0)
                throw new InvalidOperationException("Interrupted.");

            return _protection.Protect(text);
        }

        public string? Unprotect(string protectedText) => IsOtherAccount ? null : _protection.Unprotect(protectedText);
    }
}
