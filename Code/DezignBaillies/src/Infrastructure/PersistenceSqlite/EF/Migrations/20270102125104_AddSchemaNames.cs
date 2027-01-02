using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersistenceSqlite.EF.Migrations
{
    /// <inheritdoc />
    public partial class AddSchemaNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SchemaName",
                table: "Views",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SchemaName",
                table: "Tables",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SchemaName",
                table: "StoredProcedures",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SchemaName",
                table: "Functions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DatabaseId",
                table: "Tables",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DatabaseId",
                table: "Views",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DatabaseId",
                table: "StoredProcedures",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DatabaseId",
                table: "Functions",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // Each object receives the name of its schema and its rank among all the objects of its database.
            foreach (var table in new[] { "Tables", "Views", "StoredProcedures", "Functions" })
            {
                migrationBuilder.Sql($"""
                    UPDATE {table} SET DatabaseId = o.DatabaseId, SchemaName = o.SchemaName, Position = o.Position
                    FROM (SELECT t.Id, s.DatabaseId, s.Name AS SchemaName,
                            ROW_NUMBER() OVER (PARTITION BY s.DatabaseId ORDER BY s.Position, t.Position) - 1 AS Position
                        FROM {table} t JOIN Schemas s ON s.Id = t.SchemaId) o
                    WHERE o.Id = {table}.Id
                    """);
            }

            migrationBuilder.DropForeignKey(
                name: "FK_Functions_Schemas_SchemaId",
                table: "Functions");

            migrationBuilder.DropForeignKey(
                name: "FK_StoredProcedures_Schemas_SchemaId",
                table: "StoredProcedures");

            migrationBuilder.DropForeignKey(
                name: "FK_Tables_Schemas_SchemaId",
                table: "Tables");

            migrationBuilder.DropForeignKey(
                name: "FK_Views_Schemas_SchemaId",
                table: "Views");

            migrationBuilder.DropIndex(
                name: "IX_Views_SchemaId_Name",
                table: "Views");

            migrationBuilder.DropIndex(
                name: "IX_Tables_SchemaId_Name",
                table: "Tables");

            migrationBuilder.DropIndex(
                name: "IX_StoredProcedures_SchemaId_Name",
                table: "StoredProcedures");

            migrationBuilder.DropIndex(
                name: "IX_Functions_SchemaId_Name",
                table: "Functions");

            migrationBuilder.DropColumn(
                name: "SchemaId",
                table: "Tables");

            migrationBuilder.DropColumn(
                name: "SchemaId",
                table: "Views");

            migrationBuilder.DropColumn(
                name: "SchemaId",
                table: "StoredProcedures");

            migrationBuilder.DropColumn(
                name: "SchemaId",
                table: "Functions");

            migrationBuilder.AlterColumn<string>(
                name: "SchemaName",
                table: "SpecificObjects",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "TEXT");

            migrationBuilder.AlterColumn<string>(
                name: "SchemaName",
                table: "PerspectiveTables",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "TEXT");

            migrationBuilder.AlterColumn<string>(
                name: "SchemaName",
                table: "PerspectiveFavoriteColumns",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "TEXT");

            migrationBuilder.AlterColumn<string>(
                name: "SchemaName",
                table: "FavoriteColumns",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "TEXT");

            migrationBuilder.CreateIndex(
                name: "IX_Views_DatabaseId_Name",
                table: "Views",
                columns: new[] { "DatabaseId", "Name" },
                unique: true,
                filter: "SchemaName IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Views_DatabaseId_SchemaName_Name",
                table: "Views",
                columns: new[] { "DatabaseId", "SchemaName", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tables_DatabaseId_Name",
                table: "Tables",
                columns: new[] { "DatabaseId", "Name" },
                unique: true,
                filter: "SchemaName IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Tables_DatabaseId_SchemaName_Name",
                table: "Tables",
                columns: new[] { "DatabaseId", "SchemaName", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StoredProcedures_DatabaseId_Name",
                table: "StoredProcedures",
                columns: new[] { "DatabaseId", "Name" },
                unique: true,
                filter: "SchemaName IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StoredProcedures_DatabaseId_SchemaName_Name",
                table: "StoredProcedures",
                columns: new[] { "DatabaseId", "SchemaName", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PerspectiveTables_PerspectiveId_TableName",
                table: "PerspectiveTables",
                columns: new[] { "PerspectiveId", "TableName" },
                unique: true,
                filter: "SchemaName IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PerspectiveFavoriteColumns_PerspectiveId_TableName_ColumnName",
                table: "PerspectiveFavoriteColumns",
                columns: new[] { "PerspectiveId", "TableName", "ColumnName" },
                unique: true,
                filter: "SchemaName IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Functions_DatabaseId_Name",
                table: "Functions",
                columns: new[] { "DatabaseId", "Name" },
                unique: true,
                filter: "SchemaName IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Functions_DatabaseId_SchemaName_Name",
                table: "Functions",
                columns: new[] { "DatabaseId", "SchemaName", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FavoriteColumns_DisplayModelId_TableName_ColumnName",
                table: "FavoriteColumns",
                columns: new[] { "DisplayModelId", "TableName", "ColumnName" },
                unique: true,
                filter: "SchemaName IS NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Functions_Databases_DatabaseId",
                table: "Functions",
                column: "DatabaseId",
                principalTable: "Databases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_StoredProcedures_Databases_DatabaseId",
                table: "StoredProcedures",
                column: "DatabaseId",
                principalTable: "Databases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Tables_Databases_DatabaseId",
                table: "Tables",
                column: "DatabaseId",
                principalTable: "Databases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Views_Databases_DatabaseId",
                table: "Views",
                column: "DatabaseId",
                principalTable: "Databases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SchemaId",
                table: "Tables",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SchemaId",
                table: "Views",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SchemaId",
                table: "StoredProcedures",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SchemaId",
                table: "Functions",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("""
                INSERT INTO Schemas (DatabaseId, Name, Position)
                SELECT DatabaseId, SchemaName, ROW_NUMBER() OVER (PARTITION BY DatabaseId ORDER BY SchemaName) - 1
                FROM (SELECT DatabaseId, IFNULL(SchemaName, '') AS SchemaName FROM Tables
                    UNION SELECT DatabaseId, IFNULL(SchemaName, '') FROM Views
                    UNION SELECT DatabaseId, IFNULL(SchemaName, '') FROM StoredProcedures
                    UNION SELECT DatabaseId, IFNULL(SchemaName, '') FROM Functions)
                """);
            foreach (var table in new[] { "Tables", "Views", "StoredProcedures", "Functions" })
                migrationBuilder.Sql($"UPDATE {table} SET SchemaId = (SELECT s.Id FROM Schemas s WHERE s.DatabaseId = {table}.DatabaseId AND s.Name = IFNULL({table}.SchemaName, ''))");

            migrationBuilder.DropForeignKey(
                name: "FK_Functions_Databases_DatabaseId",
                table: "Functions");

            migrationBuilder.DropForeignKey(
                name: "FK_StoredProcedures_Databases_DatabaseId",
                table: "StoredProcedures");

            migrationBuilder.DropForeignKey(
                name: "FK_Tables_Databases_DatabaseId",
                table: "Tables");

            migrationBuilder.DropForeignKey(
                name: "FK_Views_Databases_DatabaseId",
                table: "Views");

            migrationBuilder.DropIndex(
                name: "IX_Views_DatabaseId_Name",
                table: "Views");

            migrationBuilder.DropIndex(
                name: "IX_Views_DatabaseId_SchemaName_Name",
                table: "Views");

            migrationBuilder.DropIndex(
                name: "IX_Tables_DatabaseId_Name",
                table: "Tables");

            migrationBuilder.DropIndex(
                name: "IX_Tables_DatabaseId_SchemaName_Name",
                table: "Tables");

            migrationBuilder.DropIndex(
                name: "IX_StoredProcedures_DatabaseId_Name",
                table: "StoredProcedures");

            migrationBuilder.DropIndex(
                name: "IX_StoredProcedures_DatabaseId_SchemaName_Name",
                table: "StoredProcedures");

            migrationBuilder.DropIndex(
                name: "IX_PerspectiveTables_PerspectiveId_TableName",
                table: "PerspectiveTables");

            migrationBuilder.DropIndex(
                name: "IX_PerspectiveFavoriteColumns_PerspectiveId_TableName_ColumnName",
                table: "PerspectiveFavoriteColumns");

            migrationBuilder.DropIndex(
                name: "IX_Functions_DatabaseId_Name",
                table: "Functions");

            migrationBuilder.DropIndex(
                name: "IX_Functions_DatabaseId_SchemaName_Name",
                table: "Functions");

            migrationBuilder.DropIndex(
                name: "IX_FavoriteColumns_DisplayModelId_TableName_ColumnName",
                table: "FavoriteColumns");

            migrationBuilder.DropColumn(
                name: "SchemaName",
                table: "Views");

            migrationBuilder.DropColumn(
                name: "SchemaName",
                table: "Tables");

            migrationBuilder.DropColumn(
                name: "SchemaName",
                table: "StoredProcedures");

            migrationBuilder.DropColumn(
                name: "SchemaName",
                table: "Functions");

            migrationBuilder.DropColumn(
                name: "DatabaseId",
                table: "Tables");

            migrationBuilder.DropColumn(
                name: "DatabaseId",
                table: "Views");

            migrationBuilder.DropColumn(
                name: "DatabaseId",
                table: "StoredProcedures");

            migrationBuilder.DropColumn(
                name: "DatabaseId",
                table: "Functions");

            migrationBuilder.AlterColumn<string>(
                name: "SchemaName",
                table: "SpecificObjects",
                type: "TEXT",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "SchemaName",
                table: "PerspectiveTables",
                type: "TEXT",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "SchemaName",
                table: "PerspectiveFavoriteColumns",
                type: "TEXT",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "SchemaName",
                table: "FavoriteColumns",
                type: "TEXT",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Views_SchemaId_Name",
                table: "Views",
                columns: new[] { "SchemaId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tables_SchemaId_Name",
                table: "Tables",
                columns: new[] { "SchemaId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StoredProcedures_SchemaId_Name",
                table: "StoredProcedures",
                columns: new[] { "SchemaId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Functions_SchemaId_Name",
                table: "Functions",
                columns: new[] { "SchemaId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Schemas_DatabaseId_Name",
                table: "Schemas",
                columns: new[] { "DatabaseId", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Functions_Schemas_SchemaId",
                table: "Functions",
                column: "SchemaId",
                principalTable: "Schemas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_StoredProcedures_Schemas_SchemaId",
                table: "StoredProcedures",
                column: "SchemaId",
                principalTable: "Schemas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Tables_Schemas_SchemaId",
                table: "Tables",
                column: "SchemaId",
                principalTable: "Schemas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Views_Schemas_SchemaId",
                table: "Views",
                column: "SchemaId",
                principalTable: "Schemas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
