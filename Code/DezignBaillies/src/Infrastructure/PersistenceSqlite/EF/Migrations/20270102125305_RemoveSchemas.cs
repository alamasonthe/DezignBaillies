using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersistenceSqlite.EF.Migrations
{
    /// <inheritdoc />
    public partial class RemoveSchemas : Migration
    {
        // Databases of the SQLite module, then the models of perspectives and favorites that they use.
        private static string SqliteDatabases { get; set; } = "SELECT Id FROM Databases WHERE ContributionId = 'sqlite.database-analysis'";

        private static string SqliteModels { get; set; } =
            "SELECT m.Id FROM DisplayModels m JOIN Databases d ON m.Id IN (d.DisplayModelId, d.OwnDisplayModelId) WHERE d.ContributionId = 'sqlite.database-analysis'";

        // The analysis of SQLite gave "main" as schema name to all the objects, although SQLite has no schema.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE SpecificObjects SET SchemaName = NULL WHERE SchemaName = ''");
            ChangeSchemaName(migrationBuilder, "NULL", "SchemaName = 'main'");

            // Not in the previous migration: its tables still refer to this one until its end, and would be deleted with it.
            migrationBuilder.DropTable(
                name: "Schemas");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Schemas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DatabaseId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Schemas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Schemas_Databases_DatabaseId",
                        column: x => x.DatabaseId,
                        principalTable: "Databases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            ChangeSchemaName(migrationBuilder, "'main'", "SchemaName IS NULL");
        }

        private static void ChangeSchemaName(MigrationBuilder migrationBuilder, string value, string condition)
        {
            foreach (var table in new[] { "Tables", "Views", "StoredProcedures", "Functions" })
                migrationBuilder.Sql($"UPDATE {table} SET SchemaName = {value} WHERE {condition} AND DatabaseId IN ({SqliteDatabases})");
            migrationBuilder.Sql($"UPDATE FavoriteColumns SET SchemaName = {value} WHERE {condition} AND DisplayModelId IN ({SqliteModels})");
            foreach (var table in new[] { "PerspectiveTables", "PerspectiveFavoriteColumns" })
                migrationBuilder.Sql($"UPDATE {table} SET SchemaName = {value} WHERE {condition} AND PerspectiveId IN (SELECT Id FROM Perspectives WHERE DisplayModelId IN ({SqliteModels}))");
        }
    }
}
