using DezignBaillies.Contracts.Databases;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.EF;

public class ApplicationDbContext : DbContext
{
    private static string NoSchemaFilter { get; set; } = "SchemaName IS NULL";

    public DbSet<DatabaseDto> Databases { get; set; }
    public DbSet<TableDto> Tables { get; set; }
    public DbSet<ColumnDto> Columns { get; set; }
    public DbSet<ForeignKeyDto> ForeignKeys { get; set; }
    public DbSet<ForeignKeyColumnDto> ForeignKeyColumns { get; set; }
    public DbSet<IndexDto> Indexes { get; set; }
    public DbSet<IndexColumnDto> IndexColumns { get; set; }
    public DbSet<UniqueConstraintDto> UniqueConstraints { get; set; }
    public DbSet<UniqueConstraintColumnDto> UniqueConstraintColumns { get; set; }
    public DbSet<CheckConstraintDto> CheckConstraints { get; set; }
    public DbSet<TriggerDto> Triggers { get; set; }
    public DbSet<StructureReadingDto> StructureReadings { get; set; }
    public DbSet<SpecificDatabaseObjectReadingDto> SpecificDatabaseObjectReadings { get; set; }
    public DbSet<SpecificDatabaseObjectDto> SpecificDatabaseObjects { get; set; }
    public DbSet<ViewDto> Views { get; set; }
    public DbSet<ViewColumnDto> ViewColumns { get; set; }
    public DbSet<ViewDependencyDto> ViewDependencies { get; set; }
    public DbSet<StoredProcedureDto> StoredProcedures { get; set; }
    public DbSet<StoredProcedureDependencyDto> StoredProcedureDependencies { get; set; }
    public DbSet<ProcedureParameterDto> ProcedureParameters { get; set; }
    public DbSet<FunctionDto> Functions { get; set; }
    public DbSet<FunctionDependencyDto> FunctionDependencies { get; set; }
    public DbSet<DisplayModelDto> DisplayModels { get; set; }
    public DbSet<PerspectiveDto> Perspectives { get; set; }
    public DbSet<PerspectiveTableDto> PerspectiveTables { get; set; }
    public DbSet<PerspectiveFavoriteColumnDto> PerspectiveFavoriteColumns { get; set; }
    public DbSet<FavoriteColumnDto> FavoriteColumns { get; set; }

    public ApplicationDbContext(DbContextOptions options) : base(options)
    {
    }

    public static string GetConnectionString(string path)
    {
        // Without pooling, the file is released as soon as it is no longer used.
        return new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString();
    }

    // The location of the application database may have changed since the database was opened.
    /// <returns>The identifier of the display model that the database uses.</returns>
    public async Task<int> GetDisplayModelIdAsync(IDatabase database) =>
        await Databases.Where(item => item.Id == database.Id && item.Name == database.Name).Select(item => (int?)item.DisplayModelId).SingleOrDefaultAsync()
            ?? throw new InvalidOperationException("The database is no longer in the application database.");

    /// <summary>Deletes the models, with their perspectives and their favorites, whose database was removed and that no other one uses.</summary>
    public Task DeleteLostDisplayModelsAsync() =>
        DisplayModels.Where(model => !Databases.Any(item => item.OwnDisplayModelId == model.Id || item.DisplayModelId == model.Id)).ExecuteDeleteAsync();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var database = modelBuilder.Entity<DatabaseDto>();
        database.Property(item => item.Name).UseCollation("NOCASE");
        database.HasIndex(item => item.Name).IsUnique();

        modelBuilder.Entity<DisplayModelDto>().ComplexProperty(item => item.Settings, settings =>
        {
            settings.ToJson();
            settings.Property(item => item!.Layout).HasConversion<string>();
            settings.Property(item => item!.ColumnDisplay).HasConversion<string>();
            settings.PrimitiveCollection(item => item!.Marks).ElementType().HasConversion<string>();
        });

        // A model stays as long as a database owns it or uses it.
        database.HasOne(item => item.OwnDisplayModel).WithOne().HasForeignKey<DatabaseDto>(item => item.OwnDisplayModelId).OnDelete(DeleteBehavior.Restrict);
        database.HasOne(item => item.DisplayModel).WithMany().HasForeignKey(item => item.DisplayModelId).OnDelete(DeleteBehavior.Restrict);

        var perspective = modelBuilder.Entity<PerspectiveDto>();
        perspective.Property(item => item.Name).UseCollation("NOCASE");
        perspective.HasIndex(item => new { item.DisplayModelId, item.Name }).IsUnique();
        perspective.HasOne<DisplayModelDto>().WithMany().HasForeignKey(item => item.DisplayModelId);
        perspective.HasMany(item => item.Tables).WithOne().HasForeignKey(item => item.PerspectiveId);
        perspective.HasMany(item => item.FavoriteColumns).WithOne().HasForeignKey(item => item.PerspectiveId);

        var favorite = modelBuilder.Entity<FavoriteColumnDto>();
        favorite.HasOne<DisplayModelDto>().WithMany().HasForeignKey(item => item.DisplayModelId);

        // Deleting a database also deletes its whole structure.
        database.HasMany(item => item.Tables).WithOne().HasForeignKey(item => item.DatabaseId);
        modelBuilder.Entity<TableDto>().HasMany(item => item.Columns).WithOne().HasForeignKey(item => item.TableId);
        modelBuilder.Entity<TableDto>().HasMany(item => item.ForeignKeys).WithOne().HasForeignKey(item => item.TableId);
        modelBuilder.Entity<ForeignKeyDto>().HasOne(item => item.ReferencedTable).WithMany();
        modelBuilder.Entity<ForeignKeyDto>().HasMany(item => item.ColumnPairs).WithOne().HasForeignKey(item => item.ForeignKeyId);
        ConfigureDetails(modelBuilder);
        ConfigureSpecificDatabaseObjects(modelBuilder);
        ConfigureSpecificDatabaseObjectProperties(modelBuilder);
        ConfigureUniqueNames(modelBuilder);
        database.HasMany(item => item.Views).WithOne().HasForeignKey(item => item.DatabaseId);
        modelBuilder.Entity<ViewDto>().HasMany(item => item.Columns).WithOne().HasForeignKey(item => item.ViewId);
        var viewDependency = modelBuilder.Entity<ViewDependencyDto>();
        modelBuilder.Entity<ViewDto>().HasMany(item => item.Dependencies).WithOne().HasForeignKey(item => item.ViewId);
        viewDependency.HasOne(item => item.ReferencedTable).WithMany().HasForeignKey(item => item.ReferencedTableId).OnDelete(DeleteBehavior.Cascade);
        viewDependency.HasOne(item => item.ReferencedView).WithMany().HasForeignKey(item => item.ReferencedViewId).OnDelete(DeleteBehavior.Cascade);
        viewDependency.HasOne(item => item.ReferencedFunction).WithMany().HasForeignKey(item => item.ReferencedFunctionId).OnDelete(DeleteBehavior.Cascade);
        viewDependency.HasIndex(item => new { item.ViewId, item.Position }).IsUnique();
        database.HasMany(item => item.StoredProcedures).WithOne().HasForeignKey(item => item.DatabaseId);
        modelBuilder.Entity<StoredProcedureDto>().HasMany(item => item.Parameters).WithOne().HasForeignKey(item => item.StoredProcedureId);
        var procedureDependency = modelBuilder.Entity<StoredProcedureDependencyDto>();
        modelBuilder.Entity<StoredProcedureDto>().HasMany(item => item.Dependencies).WithOne().HasForeignKey(item => item.StoredProcedureId);
        procedureDependency.HasOne(item => item.ReferencedTable).WithMany().HasForeignKey(item => item.ReferencedTableId).OnDelete(DeleteBehavior.Cascade);
        procedureDependency.HasOne(item => item.ReferencedView).WithMany().HasForeignKey(item => item.ReferencedViewId).OnDelete(DeleteBehavior.Cascade);
        procedureDependency.HasOne(item => item.ReferencedStoredProcedure).WithMany()
            .HasForeignKey(item => item.ReferencedStoredProcedureId).OnDelete(DeleteBehavior.Cascade);
        procedureDependency.HasOne(item => item.ReferencedFunction).WithMany().HasForeignKey(item => item.ReferencedFunctionId).OnDelete(DeleteBehavior.Cascade);
        procedureDependency.HasIndex(item => new { item.StoredProcedureId, item.Position }).IsUnique();
        database.HasMany(item => item.Functions).WithOne().HasForeignKey(item => item.DatabaseId);
        var functionDependency = modelBuilder.Entity<FunctionDependencyDto>();
        modelBuilder.Entity<FunctionDto>().HasMany(item => item.Dependencies).WithOne().HasForeignKey(item => item.FunctionId);
        functionDependency.HasOne(item => item.ReferencedTable).WithMany().HasForeignKey(item => item.ReferencedTableId).OnDelete(DeleteBehavior.Cascade);
        functionDependency.HasOne(item => item.ReferencedView).WithMany().HasForeignKey(item => item.ReferencedViewId).OnDelete(DeleteBehavior.Cascade);
        functionDependency.HasOne(item => item.ReferencedFunction).WithMany().HasForeignKey(item => item.ReferencedFunctionId).OnDelete(DeleteBehavior.Cascade);
        functionDependency.HasIndex(item => new { item.FunctionId, item.Position }).IsUnique();

        // A readable text that does not depend on the order of the enumeration.
        modelBuilder.Entity<ProcedureParameterDto>().Property(item => item.Direction).HasConversion<string>();

        modelBuilder.Entity<ColumnDto>().HasIndex(item => new { item.TableId, item.Name }).IsUnique();
        modelBuilder.Entity<ForeignKeyDto>().HasIndex(item => new { item.TableId, item.Name }).IsUnique();
        modelBuilder.Entity<ForeignKeyColumnDto>().HasIndex(item => new { item.ForeignKeyId, item.Position }).IsUnique();
        modelBuilder.Entity<ViewColumnDto>().HasIndex(item => new { item.ViewId, item.Name }).IsUnique();
        modelBuilder.Entity<ProcedureParameterDto>().HasIndex(item => new { item.StoredProcedureId, item.Name }).IsUnique();
    }

    // In a unique index, SQLite accepts the same name several times when the schema name is null. The second index refuses it.
    private static void ConfigureUniqueNames(ModelBuilder modelBuilder)
    {
        var table = modelBuilder.Entity<TableDto>();
        table.HasIndex(item => new { item.DatabaseId, item.SchemaName, item.Name }).IsUnique();
        table.HasIndex(item => new { item.DatabaseId, item.Name }).IsUnique().HasFilter(NoSchemaFilter);
        var view = modelBuilder.Entity<ViewDto>();
        view.HasIndex(item => new { item.DatabaseId, item.SchemaName, item.Name }).IsUnique();
        view.HasIndex(item => new { item.DatabaseId, item.Name }).IsUnique().HasFilter(NoSchemaFilter);
        var procedure = modelBuilder.Entity<StoredProcedureDto>();
        procedure.HasIndex(item => new { item.DatabaseId, item.SchemaName, item.Name }).IsUnique();
        procedure.HasIndex(item => new { item.DatabaseId, item.Name }).IsUnique().HasFilter(NoSchemaFilter);
        var function = modelBuilder.Entity<FunctionDto>();
        function.HasIndex(item => new { item.DatabaseId, item.SchemaName, item.Name }).IsUnique();
        function.HasIndex(item => new { item.DatabaseId, item.Name }).IsUnique().HasFilter(NoSchemaFilter);

        var favorite = modelBuilder.Entity<FavoriteColumnDto>();
        favorite.HasIndex(item => new { item.DisplayModelId, item.SchemaName, item.TableName, item.ColumnName }).IsUnique();
        favorite.HasIndex(item => new { item.DisplayModelId, item.TableName, item.ColumnName }).IsUnique().HasFilter(NoSchemaFilter);
        var perspectiveTable = modelBuilder.Entity<PerspectiveTableDto>();
        perspectiveTable.HasIndex(item => new { item.PerspectiveId, item.SchemaName, item.TableName }).IsUnique();
        perspectiveTable.HasIndex(item => new { item.PerspectiveId, item.TableName }).IsUnique().HasFilter(NoSchemaFilter);
        var perspectiveFavorite = modelBuilder.Entity<PerspectiveFavoriteColumnDto>();
        perspectiveFavorite.HasIndex(item => new { item.PerspectiveId, item.SchemaName, item.TableName, item.ColumnName }).IsUnique();
        perspectiveFavorite.HasIndex(item => new { item.PerspectiveId, item.TableName, item.ColumnName }).IsUnique().HasFilter(NoSchemaFilter);
    }

    // Everything here is deleted with its table or its view.
    private static void ConfigureDetails(ModelBuilder modelBuilder)
    {
        var reading = modelBuilder.Entity<StructureReadingDto>();
        modelBuilder.Entity<DatabaseDto>().HasMany(item => item.Readings).WithOne().HasForeignKey(item => item.DatabaseId);
        reading.HasIndex(item => new { item.DatabaseId, item.Kind }).IsUnique();
        reading.Property(item => item.Kind).HasConversion<string>();
        reading.Property(item => item.State).HasConversion<string>();

        var foreignKey = modelBuilder.Entity<ForeignKeyDto>();
        foreignKey.Property(item => item.DeleteAction).HasConversion<string>();
        foreignKey.Property(item => item.UpdateAction).HasConversion<string>();

        var table = modelBuilder.Entity<TableDto>();
        var view = modelBuilder.Entity<ViewDto>();
        var index = modelBuilder.Entity<IndexDto>();
        table.HasMany(item => item.Indexes).WithOne().HasForeignKey(item => item.TableId).OnDelete(DeleteBehavior.Cascade);
        view.HasMany(item => item.Indexes).WithOne().HasForeignKey(item => item.ViewId).OnDelete(DeleteBehavior.Cascade);
        index.HasIndex(item => new { item.TableId, item.Name }).IsUnique();
        index.HasIndex(item => new { item.ViewId, item.Name }).IsUnique();
        index.ToTable(item => item.HasCheckConstraint("CK_Indexes_Owner", "(TableId IS NULL) <> (ViewId IS NULL)"));
        index.HasMany(item => item.Columns).WithOne().HasForeignKey(item => item.IndexId);
        var indexColumn = modelBuilder.Entity<IndexColumnDto>();
        indexColumn.HasOne(item => item.Column).WithMany().HasForeignKey(item => item.ColumnId).OnDelete(DeleteBehavior.Cascade);
        indexColumn.HasOne(item => item.ViewColumn).WithMany().HasForeignKey(item => item.ViewColumnId).OnDelete(DeleteBehavior.Cascade);
        indexColumn.HasIndex(item => new { item.IndexId, item.Position }).IsUnique();

        // SQLite does not give the names of the constraints, and it accepts several empty names in a unique index.
        var uniqueConstraint = modelBuilder.Entity<UniqueConstraintDto>();
        table.HasMany(item => item.UniqueConstraints).WithOne().HasForeignKey(item => item.TableId);
        uniqueConstraint.HasIndex(item => new { item.TableId, item.Name }).IsUnique();
        uniqueConstraint.HasMany(item => item.Columns).WithOne().HasForeignKey(item => item.UniqueConstraintId);
        modelBuilder.Entity<UniqueConstraintColumnDto>().HasIndex(item => new { item.UniqueConstraintId, item.Position }).IsUnique();
        table.HasMany(item => item.CheckConstraints).WithOne().HasForeignKey(item => item.TableId);
        modelBuilder.Entity<CheckConstraintDto>().HasIndex(item => new { item.TableId, item.Name }).IsUnique();

        var trigger = modelBuilder.Entity<TriggerDto>();
        table.HasMany(item => item.Triggers).WithOne().HasForeignKey(item => item.TableId).OnDelete(DeleteBehavior.Cascade);
        view.HasMany(item => item.Triggers).WithOne().HasForeignKey(item => item.ViewId).OnDelete(DeleteBehavior.Cascade);
        trigger.HasIndex(item => new { item.TableId, item.Name }).IsUnique();
        trigger.HasIndex(item => new { item.ViewId, item.Name }).IsUnique();
        trigger.ToTable(item => item.HasCheckConstraint("CK_Triggers_Owner", "(TableId IS NULL) <> (ViewId IS NULL)"));
        trigger.Property(item => item.Timing).HasConversion<string>();
        trigger.PrimitiveCollection(item => item.Events).ElementType().HasConversion<string>();
    }

    private static void ConfigureSpecificDatabaseObjects(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DatabaseDto>().HasMany(item => item.SpecificDatabaseObjectReadings).WithOne().HasForeignKey(item => item.DatabaseId);
        var reading = modelBuilder.Entity<SpecificDatabaseObjectReadingDto>();
        reading.HasIndex(item => new { item.DatabaseId, item.SpecificDatabaseObjectType }).IsUnique();
        reading.Property(item => item.State).HasConversion<string>();
        reading.HasMany(item => item.SpecificDatabaseObjects).WithOne().HasForeignKey(item => item.SpecificDatabaseObjectReadingId);

        var specificObject = modelBuilder.Entity<SpecificDatabaseObjectDto>();
        specificObject.HasOne(item => item.Table).WithMany().HasForeignKey(item => item.TableId).OnDelete(DeleteBehavior.Cascade);
        specificObject.HasOne(item => item.View).WithMany().HasForeignKey(item => item.ViewId).OnDelete(DeleteBehavior.Cascade);
        specificObject.ToTable(item => item.HasCheckConstraint("CK_SpecificDatabaseObjects_Owner", "TableId IS NULL OR ViewId IS NULL"));
        specificObject.ComplexCollection(item => item.Properties, item => item.ToJson());
    }

    // They are always read with their object, so they do not need their own table.
    private static void ConfigureSpecificDatabaseObjectProperties(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TableDto>().ComplexCollection(item => item.SpecificDatabaseObjectProperties, item => item.ToJson());
        modelBuilder.Entity<TableDto>().ComplexCollection(item => item.PrimaryKeyProperties, item => item.ToJson());
        modelBuilder.Entity<ColumnDto>().ComplexCollection(item => item.SpecificDatabaseObjectProperties, item => item.ToJson());
        modelBuilder.Entity<ForeignKeyDto>().ComplexCollection(item => item.SpecificDatabaseObjectProperties, item => item.ToJson());
        modelBuilder.Entity<IndexDto>().ComplexCollection(item => item.SpecificDatabaseObjectProperties, item => item.ToJson());
        modelBuilder.Entity<UniqueConstraintDto>().ComplexCollection(item => item.SpecificDatabaseObjectProperties, item => item.ToJson());
        modelBuilder.Entity<CheckConstraintDto>().ComplexCollection(item => item.SpecificDatabaseObjectProperties, item => item.ToJson());
        modelBuilder.Entity<TriggerDto>().ComplexCollection(item => item.SpecificDatabaseObjectProperties, item => item.ToJson());
    }
}
