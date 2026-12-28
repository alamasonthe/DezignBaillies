using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersistenceSqlite.EF.Migrations
{
    /// <inheritdoc />
    public partial class AddStoredProcedureDependencies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AreDependenciesKnown",
                table: "StoredProcedures",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "DependenciesError",
                table: "StoredProcedures",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StoredProcedureDependencies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    StoredProcedureId = table.Column<int>(type: "INTEGER", nullable: false),
                    ReferencedStoredProcedureId = table.Column<int>(type: "INTEGER", nullable: true),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    ReferencedTableId = table.Column<int>(type: "INTEGER", nullable: true),
                    ReferencedViewId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoredProcedureDependencies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StoredProcedureDependencies_StoredProcedures_ReferencedStoredProcedureId",
                        column: x => x.ReferencedStoredProcedureId,
                        principalTable: "StoredProcedures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StoredProcedureDependencies_StoredProcedures_StoredProcedureId",
                        column: x => x.StoredProcedureId,
                        principalTable: "StoredProcedures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StoredProcedureDependencies_Tables_ReferencedTableId",
                        column: x => x.ReferencedTableId,
                        principalTable: "Tables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StoredProcedureDependencies_Views_ReferencedViewId",
                        column: x => x.ReferencedViewId,
                        principalTable: "Views",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StoredProcedureDependencies_ReferencedStoredProcedureId",
                table: "StoredProcedureDependencies",
                column: "ReferencedStoredProcedureId");

            migrationBuilder.CreateIndex(
                name: "IX_StoredProcedureDependencies_ReferencedTableId",
                table: "StoredProcedureDependencies",
                column: "ReferencedTableId");

            migrationBuilder.CreateIndex(
                name: "IX_StoredProcedureDependencies_ReferencedViewId",
                table: "StoredProcedureDependencies",
                column: "ReferencedViewId");

            migrationBuilder.CreateIndex(
                name: "IX_StoredProcedureDependencies_StoredProcedureId_Position",
                table: "StoredProcedureDependencies",
                columns: new[] { "StoredProcedureId", "Position" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StoredProcedureDependencies");

            migrationBuilder.DropColumn(
                name: "AreDependenciesKnown",
                table: "StoredProcedures");

            migrationBuilder.DropColumn(
                name: "DependenciesError",
                table: "StoredProcedures");
        }
    }
}
