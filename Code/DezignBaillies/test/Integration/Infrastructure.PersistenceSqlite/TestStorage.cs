using DezignBaillies.Contracts.CrossCutting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PersistenceSqlite;
using PersistenceSqlite.EF;
using PersistenceSqlite.EF.Migrations;
using TextProtectionDpapi;

namespace Integration;

internal class TestSettings : ISettingsRepository
{
    public string? DatabasePath { get; set; }

    public Task<string?> GetSetting(string key) => Task.FromResult(key == "DatabasePath" ? DatabasePath : null);
    public Task<string?> GetSetting(string moduleName, string key) => throw new NotSupportedException();
    public Task<bool> SaveSetting(string key, string value) => throw new NotSupportedException();
    public Task<bool> SaveSetting(string moduleName, string key, string value) => throw new NotSupportedException();
    public Task<string?> GetJsonSectionSettings(string sectionName) => throw new NotSupportedException();
    public Task<bool> SaveJsonSectionSettings(string sectionName, string jsonPayload) => throw new NotSupportedException();
}

internal class TestLogger : ILogger
{
    public event Action<string>? LineLogged;
    public IList<string> Messages { get; set; } = [];

    public void Log(LogLevelEnum logLevel, string message)
    {
        Messages.Add(message);
        LineLogged?.Invoke(message);
    }
}

// Behaves like the next version of the application, which adds a column.
internal class NextVersionStorage(ISettingsRepository settings) : ApplicationStorage(settings, new TextProtection(), new TestLogger())
{
    protected override ApplicationDbContext CreateContext(string path)
    {
        return new NextVersionDbContext(new DbContextOptionsBuilder()
            .UseSqlite(ApplicationDbContext.GetConnectionString(path))
            .ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning))
            .Options);
    }
}

internal class NextVersionDbContext(DbContextOptions options) : ApplicationDbContext(options);

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261227204954_InitialCreate")]
internal class FirstVersionMigration : InitialCreate;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261227224128_AddStructure")]
internal class SecondVersionMigration : AddStructure;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261228004234_ProtectConnectionSettings")]
internal class ThirdVersionMigration : ProtectConnectionSettings;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261228084933_AddViewsAndStoredProcedures")]
internal class FourthVersionMigration : AddViewsAndStoredProcedures;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261228105811_AddLastAnalysisDate")]
internal class FifthVersionMigration : AddLastAnalysisDate;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261228175230_AddPerspectives")]
internal class SixthVersionMigration : AddPerspectives;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261228194017_AddViewDependencies")]
internal class SeventhVersionMigration : AddViewDependencies;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261228205554_AddViewDependenciesError")]
internal class EighthVersionMigration : AddViewDependenciesError;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261228215952_AddStoredProcedureDependencies")]
internal class NinthVersionMigration : AddStoredProcedureDependencies;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261228224755_AddFunctions")]
internal class TenthVersionMigration : AddFunctions;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261229113010_AddFavoriteColumns")]
internal class EleventhVersionMigration : AddFavoriteColumns;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261229120743_AddPerspectiveFavorites")]
internal class TwelfthVersionMigration : AddPerspectiveFavorites;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261229125231_AddUsedColumns")]
internal class ThirteenthVersionMigration : AddUsedColumns;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261229142553_AddLastOpeningDate")]
internal class FourteenthVersionMigration : AddLastOpeningDate;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261229150342_AddCommonObjects")]
internal class CurrentVersionMigration : AddCommonObjects;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261229192335_AddSpecificObjects")]
internal class SixteenthVersionMigration : AddSpecificObjects;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261229202913_AddSpecificProperties")]
internal class SeventeenthVersionMigration : AddSpecificProperties;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261229222244_AddDisplayModels")]
internal class EighteenthVersionMigration : AddDisplayModels;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261229225657_AddDisplaySettings")]
internal class NineteenthVersionMigration : AddDisplaySettings;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261230192450_ProtectSqlTexts")]
internal class TwentiethVersionMigration : ProtectSqlTexts;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20261231215624_AddTriggerProperties")]
internal class TwentyFirstVersionMigration : AddTriggerProperties;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20270102125104_AddSchemaNames")]
internal class TwentySecondVersionMigration : AddSchemaNames;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20270102125305_RemoveSchemas")]
internal class TwentyThirdVersionMigration : RemoveSchemas;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20270102151916_MoveCreatedFor")]
internal class TwentyFourthVersionMigration : MoveCreatedFor;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20270102154752_RenameSpecificDatabaseObjects")]
internal class TwentyFifthVersionMigration : RenameSpecificDatabaseObjects;

[DbContext(typeof(NextVersionDbContext))]
[Migration("20270102181811_MoveUnreadParts")]
internal class TwentySixthVersionMigration : MoveUnreadParts;

[DbContext(typeof(NextVersionDbContext))]
[Migration("29990101000000_AddNotes")]
internal class NextVersionMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("Notes", "Databases", "TEXT", nullable: true);
    }
}
