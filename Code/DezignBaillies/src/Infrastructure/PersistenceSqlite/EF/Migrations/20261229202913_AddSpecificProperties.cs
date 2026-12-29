using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersistenceSqlite.EF.Migrations
{
    /// <inheritdoc />
    public partial class AddSpecificProperties : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SpecificProperties",
                table: "UniqueConstraints",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "CreatedFor",
                table: "Tables",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PrimaryKeyProperties",
                table: "Tables",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "SpecificProperties",
                table: "Tables",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "SpecificProperties",
                table: "Indexes",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "SpecificProperties",
                table: "ForeignKeys",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "SpecificProperties",
                table: "Columns",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "SpecificProperties",
                table: "CheckConstraints",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SpecificProperties",
                table: "UniqueConstraints");

            migrationBuilder.DropColumn(
                name: "CreatedFor",
                table: "Tables");

            migrationBuilder.DropColumn(
                name: "PrimaryKeyProperties",
                table: "Tables");

            migrationBuilder.DropColumn(
                name: "SpecificProperties",
                table: "Tables");

            migrationBuilder.DropColumn(
                name: "SpecificProperties",
                table: "Indexes");

            migrationBuilder.DropColumn(
                name: "SpecificProperties",
                table: "ForeignKeys");

            migrationBuilder.DropColumn(
                name: "SpecificProperties",
                table: "Columns");

            migrationBuilder.DropColumn(
                name: "SpecificProperties",
                table: "CheckConstraints");
        }
    }
}
