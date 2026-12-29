using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersistenceSqlite.EF.Migrations
{
    /// <inheritdoc />
    public partial class AddCommonObjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPrimaryKeyNameGenerated",
                table: "Tables",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeleteAction",
                table: "ForeignKeys",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsNameGenerated",
                table: "ForeignKeys",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UpdateAction",
                table: "ForeignKeys",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ComputedExpression",
                table: "Columns",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultExpression",
                table: "Columns",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAutoIncrement",
                table: "Columns",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsComputed",
                table: "Columns",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "CheckConstraints",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TableId = table.Column<int>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: true),
                    IsNameGenerated = table.Column<bool>(type: "INTEGER", nullable: true),
                    Expression = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckConstraints", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CheckConstraints_Tables_TableId",
                        column: x => x.TableId,
                        principalTable: "Tables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Indexes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TableId = table.Column<int>(type: "INTEGER", nullable: true),
                    ViewId = table.Column<int>(type: "INTEGER", nullable: true),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    IsUnique = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsFiltered = table.Column<bool>(type: "INTEGER", nullable: false),
                    FilterExpression = table.Column<string>(type: "TEXT", nullable: true),
                    Definition = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Indexes", x => x.Id);
                    table.CheckConstraint("CK_Indexes_Owner", "(TableId IS NULL) <> (ViewId IS NULL)");
                    table.ForeignKey(
                        name: "FK_Indexes_Tables_TableId",
                        column: x => x.TableId,
                        principalTable: "Tables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Indexes_Views_ViewId",
                        column: x => x.ViewId,
                        principalTable: "Views",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StructureReadings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DatabaseId = table.Column<int>(type: "INTEGER", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", nullable: false),
                    State = table.Column<string>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: true)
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

            migrationBuilder.CreateTable(
                name: "Triggers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TableId = table.Column<int>(type: "INTEGER", nullable: true),
                    ViewId = table.Column<int>(type: "INTEGER", nullable: true),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Timing = table.Column<string>(type: "TEXT", nullable: true),
                    Events = table.Column<string>(type: "TEXT", nullable: false),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    Definition = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Triggers", x => x.Id);
                    table.CheckConstraint("CK_Triggers_Owner", "(TableId IS NULL) <> (ViewId IS NULL)");
                    table.ForeignKey(
                        name: "FK_Triggers_Tables_TableId",
                        column: x => x.TableId,
                        principalTable: "Tables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Triggers_Views_ViewId",
                        column: x => x.ViewId,
                        principalTable: "Views",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UniqueConstraints",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TableId = table.Column<int>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: true),
                    IsNameGenerated = table.Column<bool>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UniqueConstraints", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UniqueConstraints_Tables_TableId",
                        column: x => x.TableId,
                        principalTable: "Tables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IndexColumns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    IndexId = table.Column<int>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    ColumnId = table.Column<int>(type: "INTEGER", nullable: true),
                    ViewColumnId = table.Column<int>(type: "INTEGER", nullable: true),
                    Expression = table.Column<string>(type: "TEXT", nullable: true),
                    IsDescending = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IndexColumns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IndexColumns_Columns_ColumnId",
                        column: x => x.ColumnId,
                        principalTable: "Columns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IndexColumns_Indexes_IndexId",
                        column: x => x.IndexId,
                        principalTable: "Indexes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IndexColumns_ViewColumns_ViewColumnId",
                        column: x => x.ViewColumnId,
                        principalTable: "ViewColumns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UniqueConstraintColumns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UniqueConstraintId = table.Column<int>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    ColumnId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UniqueConstraintColumns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UniqueConstraintColumns_Columns_ColumnId",
                        column: x => x.ColumnId,
                        principalTable: "Columns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UniqueConstraintColumns_UniqueConstraints_UniqueConstraintId",
                        column: x => x.UniqueConstraintId,
                        principalTable: "UniqueConstraints",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CheckConstraints_TableId_Name",
                table: "CheckConstraints",
                columns: new[] { "TableId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IndexColumns_ColumnId",
                table: "IndexColumns",
                column: "ColumnId");

            migrationBuilder.CreateIndex(
                name: "IX_IndexColumns_IndexId_Position",
                table: "IndexColumns",
                columns: new[] { "IndexId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IndexColumns_ViewColumnId",
                table: "IndexColumns",
                column: "ViewColumnId");

            migrationBuilder.CreateIndex(
                name: "IX_Indexes_TableId_Name",
                table: "Indexes",
                columns: new[] { "TableId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Indexes_ViewId_Name",
                table: "Indexes",
                columns: new[] { "ViewId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StructureReadings_DatabaseId_Kind",
                table: "StructureReadings",
                columns: new[] { "DatabaseId", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Triggers_TableId_Name",
                table: "Triggers",
                columns: new[] { "TableId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Triggers_ViewId_Name",
                table: "Triggers",
                columns: new[] { "ViewId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UniqueConstraintColumns_ColumnId",
                table: "UniqueConstraintColumns",
                column: "ColumnId");

            migrationBuilder.CreateIndex(
                name: "IX_UniqueConstraintColumns_UniqueConstraintId_Position",
                table: "UniqueConstraintColumns",
                columns: new[] { "UniqueConstraintId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UniqueConstraints_TableId_Name",
                table: "UniqueConstraints",
                columns: new[] { "TableId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CheckConstraints");

            migrationBuilder.DropTable(
                name: "IndexColumns");

            migrationBuilder.DropTable(
                name: "StructureReadings");

            migrationBuilder.DropTable(
                name: "Triggers");

            migrationBuilder.DropTable(
                name: "UniqueConstraintColumns");

            migrationBuilder.DropTable(
                name: "Indexes");

            migrationBuilder.DropTable(
                name: "UniqueConstraints");

            migrationBuilder.DropColumn(
                name: "IsPrimaryKeyNameGenerated",
                table: "Tables");

            migrationBuilder.DropColumn(
                name: "DeleteAction",
                table: "ForeignKeys");

            migrationBuilder.DropColumn(
                name: "IsNameGenerated",
                table: "ForeignKeys");

            migrationBuilder.DropColumn(
                name: "UpdateAction",
                table: "ForeignKeys");

            migrationBuilder.DropColumn(
                name: "ComputedExpression",
                table: "Columns");

            migrationBuilder.DropColumn(
                name: "DefaultExpression",
                table: "Columns");

            migrationBuilder.DropColumn(
                name: "IsAutoIncrement",
                table: "Columns");

            migrationBuilder.DropColumn(
                name: "IsComputed",
                table: "Columns");
        }
    }
}
