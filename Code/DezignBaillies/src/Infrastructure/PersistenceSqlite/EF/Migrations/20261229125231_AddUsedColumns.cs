using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersistenceSqlite.EF.Migrations
{
    /// <inheritdoc />
    public partial class AddUsedColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AreColumnsSearched",
                table: "ViewDependencies",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "UsedColumns",
                table: "ViewDependencies",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AreColumnsSearched",
                table: "StoredProcedureDependencies",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "UsedColumns",
                table: "StoredProcedureDependencies",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AreColumnsSearched",
                table: "FunctionDependencies",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "UsedColumns",
                table: "FunctionDependencies",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AreColumnsSearched",
                table: "ViewDependencies");

            migrationBuilder.DropColumn(
                name: "UsedColumns",
                table: "ViewDependencies");

            migrationBuilder.DropColumn(
                name: "AreColumnsSearched",
                table: "StoredProcedureDependencies");

            migrationBuilder.DropColumn(
                name: "UsedColumns",
                table: "StoredProcedureDependencies");

            migrationBuilder.DropColumn(
                name: "AreColumnsSearched",
                table: "FunctionDependencies");

            migrationBuilder.DropColumn(
                name: "UsedColumns",
                table: "FunctionDependencies");
        }
    }
}
