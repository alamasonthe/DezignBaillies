using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersistenceSqlite.EF.Migrations
{
    /// <inheritdoc />
    public partial class RenameSpecificDatabaseObjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "SpecificProperties",
                table: "UniqueConstraints",
                newName: "SpecificDatabaseObjectProperties");

            migrationBuilder.RenameColumn(
                name: "SpecificProperties",
                table: "Triggers",
                newName: "SpecificDatabaseObjectProperties");

            migrationBuilder.RenameColumn(
                name: "SpecificProperties",
                table: "Tables",
                newName: "SpecificDatabaseObjectProperties");

            migrationBuilder.RenameColumn(
                name: "SpecificProperties",
                table: "Indexes",
                newName: "SpecificDatabaseObjectProperties");

            migrationBuilder.RenameColumn(
                name: "SpecificProperties",
                table: "ForeignKeys",
                newName: "SpecificDatabaseObjectProperties");

            migrationBuilder.RenameColumn(
                name: "SpecificProperties",
                table: "Columns",
                newName: "SpecificDatabaseObjectProperties");

            migrationBuilder.RenameColumn(
                name: "SpecificProperties",
                table: "CheckConstraints",
                newName: "SpecificDatabaseObjectProperties");

            migrationBuilder.CreateTable(
                name: "SpecificDatabaseObjectReadings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DatabaseId = table.Column<int>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    SpecificDatabaseObjectType = table.Column<string>(type: "TEXT", nullable: false),
                    SpecificDatabaseObjectTypePluralName = table.Column<string>(type: "TEXT", nullable: false),
                    State = table.Column<string>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpecificDatabaseObjectReadings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SpecificDatabaseObjectReadings_Databases_DatabaseId",
                        column: x => x.DatabaseId,
                        principalTable: "Databases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SpecificDatabaseObjects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SpecificDatabaseObjectReadingId = table.Column<int>(type: "INTEGER", nullable: false),
                    TableId = table.Column<int>(type: "INTEGER", nullable: true),
                    ViewId = table.Column<int>(type: "INTEGER", nullable: true),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    SchemaName = table.Column<string>(type: "TEXT", nullable: true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Definition = table.Column<string>(type: "TEXT", nullable: true),
                    IsDefinitionReadable = table.Column<bool>(type: "INTEGER", nullable: false),
                    Properties = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpecificDatabaseObjects", x => x.Id);
                    table.CheckConstraint("CK_SpecificDatabaseObjects_Owner", "TableId IS NULL OR ViewId IS NULL");
                    table.ForeignKey(
                        name: "FK_SpecificDatabaseObjects_SpecificDatabaseObjectReadings_SpecificDatabaseObjectReadingId",
                        column: x => x.SpecificDatabaseObjectReadingId,
                        principalTable: "SpecificDatabaseObjectReadings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SpecificDatabaseObjects_Tables_TableId",
                        column: x => x.TableId,
                        principalTable: "Tables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SpecificDatabaseObjects_Views_ViewId",
                        column: x => x.ViewId,
                        principalTable: "Views",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // The saved analyses keep their objects, with the same identifiers.
            migrationBuilder.Sql("""
                INSERT INTO SpecificDatabaseObjectReadings (Id, DatabaseId, Position, SpecificDatabaseObjectType, SpecificDatabaseObjectTypePluralName, State, Reason)
                SELECT Id, DatabaseId, Position, Name, PluralName, State, Reason FROM SpecificKinds;
                INSERT INTO SpecificDatabaseObjects (Id, SpecificDatabaseObjectReadingId, TableId, ViewId, Position, SchemaName, Name, Definition, IsDefinitionReadable, Properties)
                SELECT Id, SpecificKindId, TableId, ViewId, Position, SchemaName, Name, Definition, IsDefinitionReadable, Properties FROM SpecificObjects;
                UPDATE StructureReadings SET Kind = 'SpecificDatabaseObjects' WHERE Kind = 'SpecificObjects';
                UPDATE StructureReadings SET Kind = 'SpecificDatabaseObjectProperties' WHERE Kind = 'SpecificProperties';
                """);

            migrationBuilder.DropTable(
                name: "SpecificObjects");

            migrationBuilder.DropTable(
                name: "SpecificKinds");

            migrationBuilder.CreateIndex(
                name: "IX_SpecificDatabaseObjectReadings_DatabaseId_SpecificDatabaseObjectType",
                table: "SpecificDatabaseObjectReadings",
                columns: new[] { "DatabaseId", "SpecificDatabaseObjectType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SpecificDatabaseObjects_SpecificDatabaseObjectReadingId",
                table: "SpecificDatabaseObjects",
                column: "SpecificDatabaseObjectReadingId");

            migrationBuilder.CreateIndex(
                name: "IX_SpecificDatabaseObjects_TableId",
                table: "SpecificDatabaseObjects",
                column: "TableId");

            migrationBuilder.CreateIndex(
                name: "IX_SpecificDatabaseObjects_ViewId",
                table: "SpecificDatabaseObjects",
                column: "ViewId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "SpecificDatabaseObjectProperties",
                table: "UniqueConstraints",
                newName: "SpecificProperties");

            migrationBuilder.RenameColumn(
                name: "SpecificDatabaseObjectProperties",
                table: "Triggers",
                newName: "SpecificProperties");

            migrationBuilder.RenameColumn(
                name: "SpecificDatabaseObjectProperties",
                table: "Tables",
                newName: "SpecificProperties");

            migrationBuilder.RenameColumn(
                name: "SpecificDatabaseObjectProperties",
                table: "Indexes",
                newName: "SpecificProperties");

            migrationBuilder.RenameColumn(
                name: "SpecificDatabaseObjectProperties",
                table: "ForeignKeys",
                newName: "SpecificProperties");

            migrationBuilder.RenameColumn(
                name: "SpecificDatabaseObjectProperties",
                table: "Columns",
                newName: "SpecificProperties");

            migrationBuilder.RenameColumn(
                name: "SpecificDatabaseObjectProperties",
                table: "CheckConstraints",
                newName: "SpecificProperties");

            migrationBuilder.CreateTable(
                name: "SpecificKinds",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DatabaseId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    PluralName = table.Column<string>(type: "TEXT", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: true),
                    State = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpecificKinds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SpecificKinds_Databases_DatabaseId",
                        column: x => x.DatabaseId,
                        principalTable: "Databases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SpecificObjects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TableId = table.Column<int>(type: "INTEGER", nullable: true),
                    ViewId = table.Column<int>(type: "INTEGER", nullable: true),
                    Definition = table.Column<string>(type: "TEXT", nullable: true),
                    IsDefinitionReadable = table.Column<bool>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    SchemaName = table.Column<string>(type: "TEXT", nullable: true),
                    SpecificKindId = table.Column<int>(type: "INTEGER", nullable: false),
                    Properties = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpecificObjects", x => x.Id);
                    table.CheckConstraint("CK_SpecificObjects_Owner", "TableId IS NULL OR ViewId IS NULL");
                    table.ForeignKey(
                        name: "FK_SpecificObjects_SpecificKinds_SpecificKindId",
                        column: x => x.SpecificKindId,
                        principalTable: "SpecificKinds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SpecificObjects_Tables_TableId",
                        column: x => x.TableId,
                        principalTable: "Tables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SpecificObjects_Views_ViewId",
                        column: x => x.ViewId,
                        principalTable: "Views",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // The saved analyses keep their objects, with the same identifiers.
            migrationBuilder.Sql("""
                INSERT INTO SpecificKinds (Id, DatabaseId, Position, Name, PluralName, State, Reason)
                SELECT Id, DatabaseId, Position, SpecificDatabaseObjectType, SpecificDatabaseObjectTypePluralName, State, Reason FROM SpecificDatabaseObjectReadings;
                INSERT INTO SpecificObjects (Id, SpecificKindId, TableId, ViewId, Position, SchemaName, Name, Definition, IsDefinitionReadable, Properties)
                SELECT Id, SpecificDatabaseObjectReadingId, TableId, ViewId, Position, SchemaName, Name, Definition, IsDefinitionReadable, Properties FROM SpecificDatabaseObjects;
                UPDATE StructureReadings SET Kind = 'SpecificObjects' WHERE Kind = 'SpecificDatabaseObjects';
                UPDATE StructureReadings SET Kind = 'SpecificProperties' WHERE Kind = 'SpecificDatabaseObjectProperties';
                """);

            migrationBuilder.DropTable(
                name: "SpecificDatabaseObjects");

            migrationBuilder.DropTable(
                name: "SpecificDatabaseObjectReadings");

            migrationBuilder.CreateIndex(
                name: "IX_SpecificKinds_DatabaseId_Name",
                table: "SpecificKinds",
                columns: new[] { "DatabaseId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SpecificObjects_SpecificKindId",
                table: "SpecificObjects",
                column: "SpecificKindId");

            migrationBuilder.CreateIndex(
                name: "IX_SpecificObjects_TableId",
                table: "SpecificObjects",
                column: "TableId");

            migrationBuilder.CreateIndex(
                name: "IX_SpecificObjects_ViewId",
                table: "SpecificObjects",
                column: "ViewId");
        }
    }
}
