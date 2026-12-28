using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersistenceSqlite.EF.Migrations
{
    /// <inheritdoc />
    public partial class AddFunctions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ReferencedFunctionId",
                table: "ViewDependencies",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReferencedFunctionId",
                table: "StoredProcedureDependencies",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Functions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SchemaId = table.Column<int>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Definition = table.Column<string>(type: "TEXT", nullable: true),
                    AreDependenciesKnown = table.Column<bool>(type: "INTEGER", nullable: false),
                    DependenciesError = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Functions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Functions_Schemas_SchemaId",
                        column: x => x.SchemaId,
                        principalTable: "Schemas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FunctionDependencies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FunctionId = table.Column<int>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    ReferencedTableId = table.Column<int>(type: "INTEGER", nullable: true),
                    ReferencedViewId = table.Column<int>(type: "INTEGER", nullable: true),
                    ReferencedFunctionId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FunctionDependencies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FunctionDependencies_Functions_FunctionId",
                        column: x => x.FunctionId,
                        principalTable: "Functions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FunctionDependencies_Functions_ReferencedFunctionId",
                        column: x => x.ReferencedFunctionId,
                        principalTable: "Functions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FunctionDependencies_Tables_ReferencedTableId",
                        column: x => x.ReferencedTableId,
                        principalTable: "Tables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FunctionDependencies_Views_ReferencedViewId",
                        column: x => x.ReferencedViewId,
                        principalTable: "Views",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ViewDependencies_ReferencedFunctionId",
                table: "ViewDependencies",
                column: "ReferencedFunctionId");

            migrationBuilder.CreateIndex(
                name: "IX_StoredProcedureDependencies_ReferencedFunctionId",
                table: "StoredProcedureDependencies",
                column: "ReferencedFunctionId");

            migrationBuilder.CreateIndex(
                name: "IX_FunctionDependencies_FunctionId_Position",
                table: "FunctionDependencies",
                columns: new[] { "FunctionId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FunctionDependencies_ReferencedFunctionId",
                table: "FunctionDependencies",
                column: "ReferencedFunctionId");

            migrationBuilder.CreateIndex(
                name: "IX_FunctionDependencies_ReferencedTableId",
                table: "FunctionDependencies",
                column: "ReferencedTableId");

            migrationBuilder.CreateIndex(
                name: "IX_FunctionDependencies_ReferencedViewId",
                table: "FunctionDependencies",
                column: "ReferencedViewId");

            migrationBuilder.CreateIndex(
                name: "IX_Functions_SchemaId_Name",
                table: "Functions",
                columns: new[] { "SchemaId", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_StoredProcedureDependencies_Functions_ReferencedFunctionId",
                table: "StoredProcedureDependencies",
                column: "ReferencedFunctionId",
                principalTable: "Functions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ViewDependencies_Functions_ReferencedFunctionId",
                table: "ViewDependencies",
                column: "ReferencedFunctionId",
                principalTable: "Functions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StoredProcedureDependencies_Functions_ReferencedFunctionId",
                table: "StoredProcedureDependencies");

            migrationBuilder.DropForeignKey(
                name: "FK_ViewDependencies_Functions_ReferencedFunctionId",
                table: "ViewDependencies");

            migrationBuilder.DropTable(
                name: "FunctionDependencies");

            migrationBuilder.DropTable(
                name: "Functions");

            migrationBuilder.DropIndex(
                name: "IX_ViewDependencies_ReferencedFunctionId",
                table: "ViewDependencies");

            migrationBuilder.DropIndex(
                name: "IX_StoredProcedureDependencies_ReferencedFunctionId",
                table: "StoredProcedureDependencies");

            migrationBuilder.DropColumn(
                name: "ReferencedFunctionId",
                table: "ViewDependencies");

            migrationBuilder.DropColumn(
                name: "ReferencedFunctionId",
                table: "StoredProcedureDependencies");
        }
    }
}
