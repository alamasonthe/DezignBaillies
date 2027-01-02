using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersistenceSqlite.EF.Migrations
{
    /// <inheritdoc />
    public partial class MoveUnreadParts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "UnreadParts",
                table: "Databases",
                type: "TEXT",
                nullable: true);

            // A database without all its readings was analyzed by an older version: nothing tells what was read, so the column stays empty.
            migrationBuilder.Sql("""
                UPDATE Databases SET UnreadParts = (
                    SELECT json_group_array(json_object('Part', Part, 'State', State, 'Reason', Reason))
                    FROM (
                        SELECT CASE Kind WHEN 'StoredProcedures' THEN 'Procedures' WHEN 'ComputedColumns' THEN 'GeneratedColumns' ELSE Kind END AS Part, State, Reason
                        FROM StructureReadings
                        WHERE DatabaseId = Databases.Id AND State <> 'Complete'
                        ORDER BY Id))
                WHERE (SELECT COUNT(*) FROM StructureReadings WHERE DatabaseId = Databases.Id) = 14;
                """);

            migrationBuilder.DropTable(
                name: "StructureReadings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StructureReadings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DatabaseId = table.Column<int>(type: "INTEGER", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: true),
                    State = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StructureReadings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StructureReadings_Databases_DatabaseId",
                        column: x => x.DatabaseId,
                        principalTable: "Databases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StructureReadings_DatabaseId_Kind",
                table: "StructureReadings",
                columns: new[] { "DatabaseId", "Kind" },
                unique: true);

            migrationBuilder.Sql("""
                WITH Kinds (Kind, Part) AS (VALUES ('Tables', 'Tables'), ('Views', 'Views'), ('StoredProcedures', 'Procedures'), ('Functions', 'Functions'),
                    ('ColumnDefaults', 'ColumnDefaults'), ('ComputedColumns', 'GeneratedColumns'), ('AutoIncrements', 'AutoIncrements'), ('ForeignKeyRules', 'ForeignKeyRules'),
                    ('Indexes', 'Indexes'), ('UniqueConstraints', 'UniqueConstraints'), ('CheckConstraints', 'CheckConstraints'), ('Triggers', 'Triggers'),
                    ('SpecificDatabaseObjects', 'SpecificDatabaseObjects'), ('SpecificDatabaseObjectProperties', 'SpecificDatabaseObjectProperties'))
                INSERT INTO StructureReadings (DatabaseId, Kind, State, Reason)
                SELECT Databases.Id, Kinds.Kind, COALESCE(json_extract(unread.value, '$.State'), 'Complete'), json_extract(unread.value, '$.Reason')
                FROM Databases CROSS JOIN Kinds
                LEFT JOIN json_each(Databases.UnreadParts) AS unread ON json_extract(unread.value, '$.Part') = Kinds.Part
                WHERE Databases.UnreadParts IS NOT NULL;
                """);

            migrationBuilder.DropColumn(
                name: "UnreadParts",
                table: "Databases");
        }
    }
}
