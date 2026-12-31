using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersistenceSqlite.EF.Migrations
{
    /// <inheritdoc />
    public partial class AddTriggerProperties : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SpecificProperties",
                table: "Triggers",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            // An event that is not in these three is now a specific property of the trigger, and only a new analysis can name it.
            // Without its reading, the application says that this analysis is too old instead of showing that nothing is there.
            var knownEvents = "('Insert', 'Update', 'Delete')";
            migrationBuilder.Sql($"""
                DELETE FROM StructureReadings WHERE Kind = 'SpecificProperties' AND DatabaseId IN (
                    SELECT s.DatabaseId FROM Triggers t
                    LEFT JOIN Tables o ON o.Id = t.TableId LEFT JOIN Views v ON v.Id = t.ViewId
                    JOIN Schemas s ON s.Id = coalesce(o.SchemaId, v.SchemaId)
                    WHERE EXISTS (SELECT 1 FROM json_each(t.Events) e WHERE e.value NOT IN {knownEvents}));
                """);
            migrationBuilder.Sql($"""
                UPDATE Triggers SET Events = (SELECT json_group_array(e.value) FROM json_each(Triggers.Events) e WHERE e.value IN {knownEvents})
                WHERE EXISTS (SELECT 1 FROM json_each(Triggers.Events) e WHERE e.value NOT IN {knownEvents});
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SpecificProperties",
                table: "Triggers");
        }
    }
}
