using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersistenceSqlite.EF.Migrations
{
    /// <inheritdoc />
    public partial class AddLastOpeningDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastOpenedAt",
                table: "Databases",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastOpenedAt",
                table: "Databases");
        }
    }
}
