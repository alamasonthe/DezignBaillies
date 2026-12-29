using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersistenceSqlite.EF.Migrations
{
    /// <inheritdoc />
    public partial class AddDisplayModels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DisplayModels",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DisplayModels", x => x.Id);
                });

            migrationBuilder.AddColumn<int>(
                name: "DisplayModelId",
                table: "Databases",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "OwnDisplayModelId",
                table: "Databases",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // Each database receives its own model, with the same identifier. The perspectives and the favorites then keep their value.
            migrationBuilder.Sql("INSERT INTO DisplayModels (Id, Name) SELECT Id, Name FROM Databases");
            migrationBuilder.Sql("UPDATE Databases SET DisplayModelId = Id, OwnDisplayModelId = Id");

            migrationBuilder.DropForeignKey(
                name: "FK_FavoriteColumns_Databases_DatabaseId",
                table: "FavoriteColumns");

            migrationBuilder.DropForeignKey(
                name: "FK_Perspectives_Databases_DatabaseId",
                table: "Perspectives");

            migrationBuilder.RenameColumn(
                name: "DatabaseId",
                table: "Perspectives",
                newName: "DisplayModelId");

            migrationBuilder.RenameIndex(
                name: "IX_Perspectives_DatabaseId_Name",
                table: "Perspectives",
                newName: "IX_Perspectives_DisplayModelId_Name");

            migrationBuilder.RenameColumn(
                name: "DatabaseId",
                table: "FavoriteColumns",
                newName: "DisplayModelId");

            migrationBuilder.RenameIndex(
                name: "IX_FavoriteColumns_DatabaseId_SchemaName_TableName_ColumnName",
                table: "FavoriteColumns",
                newName: "IX_FavoriteColumns_DisplayModelId_SchemaName_TableName_ColumnName");

            migrationBuilder.CreateIndex(
                name: "IX_Databases_DisplayModelId",
                table: "Databases",
                column: "DisplayModelId");

            migrationBuilder.CreateIndex(
                name: "IX_Databases_OwnDisplayModelId",
                table: "Databases",
                column: "OwnDisplayModelId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Databases_DisplayModels_DisplayModelId",
                table: "Databases",
                column: "DisplayModelId",
                principalTable: "DisplayModels",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Databases_DisplayModels_OwnDisplayModelId",
                table: "Databases",
                column: "OwnDisplayModelId",
                principalTable: "DisplayModels",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FavoriteColumns_DisplayModels_DisplayModelId",
                table: "FavoriteColumns",
                column: "DisplayModelId",
                principalTable: "DisplayModels",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Perspectives_DisplayModels_DisplayModelId",
                table: "Perspectives",
                column: "DisplayModelId",
                principalTable: "DisplayModels",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Databases_DisplayModels_DisplayModelId",
                table: "Databases");

            migrationBuilder.DropForeignKey(
                name: "FK_Databases_DisplayModels_OwnDisplayModelId",
                table: "Databases");

            migrationBuilder.DropForeignKey(
                name: "FK_FavoriteColumns_DisplayModels_DisplayModelId",
                table: "FavoriteColumns");

            migrationBuilder.DropForeignKey(
                name: "FK_Perspectives_DisplayModels_DisplayModelId",
                table: "Perspectives");

            migrationBuilder.DropTable(
                name: "DisplayModels");

            migrationBuilder.DropIndex(
                name: "IX_Databases_DisplayModelId",
                table: "Databases");

            migrationBuilder.DropIndex(
                name: "IX_Databases_OwnDisplayModelId",
                table: "Databases");

            migrationBuilder.DropColumn(
                name: "DisplayModelId",
                table: "Databases");

            migrationBuilder.DropColumn(
                name: "OwnDisplayModelId",
                table: "Databases");

            migrationBuilder.RenameColumn(
                name: "DisplayModelId",
                table: "Perspectives",
                newName: "DatabaseId");

            migrationBuilder.RenameIndex(
                name: "IX_Perspectives_DisplayModelId_Name",
                table: "Perspectives",
                newName: "IX_Perspectives_DatabaseId_Name");

            migrationBuilder.RenameColumn(
                name: "DisplayModelId",
                table: "FavoriteColumns",
                newName: "DatabaseId");

            migrationBuilder.RenameIndex(
                name: "IX_FavoriteColumns_DisplayModelId_SchemaName_TableName_ColumnName",
                table: "FavoriteColumns",
                newName: "IX_FavoriteColumns_DatabaseId_SchemaName_TableName_ColumnName");

            migrationBuilder.AddForeignKey(
                name: "FK_FavoriteColumns_Databases_DatabaseId",
                table: "FavoriteColumns",
                column: "DatabaseId",
                principalTable: "Databases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Perspectives_Databases_DatabaseId",
                table: "Perspectives",
                column: "DatabaseId",
                principalTable: "Databases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
