using System.Globalization;
using DezignBaillies.Contracts.Comparison;

namespace SQLite.Migrations;

/// <summary>
/// Writes the whole script. ALTER TABLE does what SQLite allows, and the other tables are created again with their rows. The indexes and the triggers
/// come after all the tables, because they disappear with them.
/// </summary>
internal class MigrationWriter(IDatabaseMigration migration)
{
    private MigrationScript Script { get; set; } = new();

    internal string Write()
    {
        var plan = new MigrationPlan(migration);
        var tables = new TableWriter(plan, Script);
        var objects = new ObjectWriter(plan, Script);
        CheckForeignKeys(plan);

        Script.StartSection("WHAT IS CREATED AGAIN MUST BE LIKE ITS ANALYSIS");
        tables.CheckAnalysis();
        objects.CheckAnalysis();

        Script.StartSection("COLUMNS THAT WERE PERHAPS RENAMED");
        tables.ProposeRenamings();

        Script.StartSection("REMOVED FOR A MOMENT, BECAUSE THEY CHANGE");
        objects.DeleteChanged();

        Script.StartSection("NEW TABLES");
        tables.CreateTables();

        Script.StartSection("EXISTING TABLES");
        tables.ChangeTables();

        Script.StartSection("INDEXES");
        objects.CreateIndexes();

        Script.StartSection("VIEWS");
        objects.CreateViews();

        Script.StartSection("TRIGGERS");
        objects.CreateTriggers();

        Script.StartSection("DELETIONS: REMOVE THE COMMENT MARKS OF THE ONES THAT YOU REALLY WANT");
        new DeletionWriter(plan, Script, tables).Write();

        Script.StartSection("OTHER DIFFERENCES");
        foreach (var (difference, reason) in plan.Refused)
            Script.AddOmission($"{GetName(difference)}: {reason}");
        WriteUnreadDifferences();
        return Script.Write(GetIntroduction());
    }

    // SQLite refuses to look for the broken foreign keys when one of them references columns without key.
    private void CheckForeignKeys(MigrationPlan plan)
    {
        var tables = MigrationPlan.GetTables(plan.Compared).Where(table => table.ForeignKeys.Any(key => !new TableDesign(key.ReferencedTable).HasKey(MigrationPlan.GetReferencedNames(key)))).ToList();
        Script.CanCheckForeignKeys = tables.Count == 0;
        if (tables.Count > 0)
            Script.AddOmission($"The script does not look for rows that reference nothing, because these tables have a foreign key to columns without key: {SqlText.Join(tables.Select(table => table.Name))}.");
    }

    private void WriteUnreadDifferences()
    {
        foreach (var difference in migration.Differences.Where(difference => difference.State == DifferenceEnum.NotComparable))
            Script.AddOmission($"{GetName(difference)} cannot be compared. {DifferenceText.GetObstacle(difference)}");
        foreach (var part in migration.Comparison.UnreadParts)
            Script.AddOmission(DifferenceText.GetUnreadPart(part));
    }

    private static string GetName(IDatabaseObjectDifference difference) =>
        $"{DifferenceText.GetDatabaseObjectType(difference)} {SqlText.Quote(DifferenceText.GetName(difference))}{(difference.OwnerName is null ? "" : $" of {SqlText.Quote(difference.OwnerName)}")}";

    private IList<string> GetIntroduction() =>
    [
        $"Script to run on: {migration.ComparedName}",
        $"Model:            {migration.ReferenceName}",
        "",
        $"Structure of {migration.ComparedName}: {GetText(migration.ComparedAnalyzedAt)}",
        $"Structure of {migration.ReferenceName}: {GetText(migration.ReferenceAnalyzedAt)}",
        "The script only knows what these structures contain. Back up the database, then try the script on a copy.",
        "",
        "Run the whole script at once, outside a transaction. Everything is saved at the end, or nothing.",
        "If your tool stops at the first error, run ROLLBACK or close the connection without saving. If it continues, the end of the script cancels everything.",
        "The result 'The whole script was run.' at the end tells that the changes are saved. The foreign keys are then on for this connection.",
        "SQLite can change little in a table. For the rest, the script creates the table again and copies its rows.",
        "Such a table loses the comments of its SQL text and the names of its keys, because the structure does not contain them.",
        "Nothing is deleted by default: the deletions are written as comments."
    ];

    private static string GetText(DateTimeOffset? date) => date?.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "unknown date";
}
