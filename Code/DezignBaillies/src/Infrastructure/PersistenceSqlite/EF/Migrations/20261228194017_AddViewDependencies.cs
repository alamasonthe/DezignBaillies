using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersistenceSqlite.EF.Migrations
{
    /// <inheritdoc />
    public partial class AddViewDependencies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AreDependenciesKnown",
                table: "Views",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ViewDependencies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ViewId = table.Column<int>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    ReferencedTableId = table.Column<int>(type: "INTEGER", nullable: true),
                    ReferencedViewId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ViewDependencies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ViewDependencies_Tables_ReferencedTableId",
                        column: x => x.ReferencedTableId,
                        principalTable: "Tables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ViewDependencies_Views_ReferencedViewId",
                        column: x => x.ReferencedViewId,
                        principalTable: "Views",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ViewDependencies_Views_ViewId",
                        column: x => x.ViewId,
                        principalTable: "Views",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ViewDependencies_ReferencedTableId",
                table: "ViewDependencies",
                column: "ReferencedTableId");

            migrationBuilder.CreateIndex(
                name: "IX_ViewDependencies_ReferencedViewId",
                table: "ViewDependencies",
                column: "ReferencedViewId");

            migrationBuilder.CreateIndex(
                name: "IX_ViewDependencies_ViewId_Position",
                table: "ViewDependencies",
                columns: new[] { "ViewId", "Position" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ViewDependencies");

            migrationBuilder.DropColumn(
                name: "AreDependenciesKnown",
                table: "Views");
        }
    }
}
