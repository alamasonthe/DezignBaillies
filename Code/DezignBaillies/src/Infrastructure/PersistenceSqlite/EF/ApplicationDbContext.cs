using DezignBaillies.Contracts.Databases;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.EF;

public class ApplicationDbContext : DbContext
{
    public DbSet<DatabaseDto> Databases { get; set; }
    public DbSet<SchemaDto> Schemas { get; set; }
    public DbSet<TableDto> Tables { get; set; }
    public DbSet<ColumnDto> Columns { get; set; }
    public DbSet<ForeignKeyDto> ForeignKeys { get; set; }
    public DbSet<ForeignKeyColumnDto> ForeignKeyColumns { get; set; }
    public DbSet<ViewDto> Views { get; set; }
    public DbSet<ViewColumnDto> ViewColumns { get; set; }
    public DbSet<ViewDependencyDto> ViewDependencies { get; set; }
    public DbSet<StoredProcedureDto> StoredProcedures { get; set; }
    public DbSet<StoredProcedureDependencyDto> StoredProcedureDependencies { get; set; }
    public DbSet<ProcedureParameterDto> ProcedureParameters { get; set; }
    public DbSet<FunctionDto> Functions { get; set; }
    public DbSet<FunctionDependencyDto> FunctionDependencies { get; set; }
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
    public async Task CheckDatabaseAsync(IDatabase database)
    {
        if (!await Databases.AnyAsync(item => item.Id == database.Id && item.Name == database.Name))
            throw new InvalidOperationException("The database is no longer in the application database.");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var database = modelBuilder.Entity<DatabaseDto>();
        database.Property(item => item.Name).UseCollation("NOCASE");
        database.HasIndex(item => item.Name).IsUnique();

        var perspective = modelBuilder.Entity<PerspectiveDto>();
        perspective.Property(item => item.Name).UseCollation("NOCASE");
        perspective.HasIndex(item => new { item.DatabaseId, item.Name }).IsUnique();
        perspective.HasOne<DatabaseDto>().WithMany().HasForeignKey(item => item.DatabaseId);
        perspective.HasMany(item => item.Tables).WithOne().HasForeignKey(item => item.PerspectiveId);
        modelBuilder.Entity<PerspectiveTableDto>().HasIndex(item => new { item.PerspectiveId, item.SchemaName, item.TableName }).IsUnique();
        perspective.HasMany(item => item.FavoriteColumns).WithOne().HasForeignKey(item => item.PerspectiveId);
        modelBuilder.Entity<PerspectiveFavoriteColumnDto>().HasIndex(item => new { item.PerspectiveId, item.SchemaName, item.TableName, item.ColumnName }).IsUnique();

        var favorite = modelBuilder.Entity<FavoriteColumnDto>();
        favorite.HasOne<DatabaseDto>().WithMany().HasForeignKey(item => item.DatabaseId);
        favorite.HasIndex(item => new { item.DatabaseId, item.SchemaName, item.TableName, item.ColumnName }).IsUnique();

        // Deleting a database also deletes its whole structure, its perspectives and its favorites.
        database.HasMany(item => item.Schemas).WithOne().HasForeignKey(item => item.DatabaseId);
        modelBuilder.Entity<SchemaDto>().HasMany(item => item.Tables).WithOne().HasForeignKey(item => item.SchemaId);
        modelBuilder.Entity<TableDto>().HasMany(item => item.Columns).WithOne().HasForeignKey(item => item.TableId);
        modelBuilder.Entity<TableDto>().HasMany(item => item.ForeignKeys).WithOne().HasForeignKey(item => item.TableId);
        modelBuilder.Entity<ForeignKeyDto>().HasOne(item => item.ReferencedTable).WithMany();
        modelBuilder.Entity<ForeignKeyDto>().HasMany(item => item.ColumnPairs).WithOne().HasForeignKey(item => item.ForeignKeyId);
        modelBuilder.Entity<SchemaDto>().HasMany(item => item.Views).WithOne().HasForeignKey(item => item.SchemaId);
        modelBuilder.Entity<ViewDto>().HasMany(item => item.Columns).WithOne().HasForeignKey(item => item.ViewId);
        var viewDependency = modelBuilder.Entity<ViewDependencyDto>();
        modelBuilder.Entity<ViewDto>().HasMany(item => item.Dependencies).WithOne().HasForeignKey(item => item.ViewId);
        viewDependency.HasOne(item => item.ReferencedTable).WithMany().HasForeignKey(item => item.ReferencedTableId).OnDelete(DeleteBehavior.Cascade);
        viewDependency.HasOne(item => item.ReferencedView).WithMany().HasForeignKey(item => item.ReferencedViewId).OnDelete(DeleteBehavior.Cascade);
        viewDependency.HasOne(item => item.ReferencedFunction).WithMany().HasForeignKey(item => item.ReferencedFunctionId).OnDelete(DeleteBehavior.Cascade);
        viewDependency.HasIndex(item => new { item.ViewId, item.Position }).IsUnique();
        modelBuilder.Entity<SchemaDto>().HasMany(item => item.StoredProcedures).WithOne().HasForeignKey(item => item.SchemaId);
        modelBuilder.Entity<StoredProcedureDto>().HasMany(item => item.Parameters).WithOne().HasForeignKey(item => item.StoredProcedureId);
        var procedureDependency = modelBuilder.Entity<StoredProcedureDependencyDto>();
        modelBuilder.Entity<StoredProcedureDto>().HasMany(item => item.Dependencies).WithOne().HasForeignKey(item => item.StoredProcedureId);
        procedureDependency.HasOne(item => item.ReferencedTable).WithMany().HasForeignKey(item => item.ReferencedTableId).OnDelete(DeleteBehavior.Cascade);
        procedureDependency.HasOne(item => item.ReferencedView).WithMany().HasForeignKey(item => item.ReferencedViewId).OnDelete(DeleteBehavior.Cascade);
        procedureDependency.HasOne(item => item.ReferencedStoredProcedure).WithMany()
            .HasForeignKey(item => item.ReferencedStoredProcedureId).OnDelete(DeleteBehavior.Cascade);
        procedureDependency.HasOne(item => item.ReferencedFunction).WithMany().HasForeignKey(item => item.ReferencedFunctionId).OnDelete(DeleteBehavior.Cascade);
        procedureDependency.HasIndex(item => new { item.StoredProcedureId, item.Position }).IsUnique();
        modelBuilder.Entity<SchemaDto>().HasMany(item => item.Functions).WithOne().HasForeignKey(item => item.SchemaId);
        var functionDependency = modelBuilder.Entity<FunctionDependencyDto>();
        modelBuilder.Entity<FunctionDto>().HasMany(item => item.Dependencies).WithOne().HasForeignKey(item => item.FunctionId);
        functionDependency.HasOne(item => item.ReferencedTable).WithMany().HasForeignKey(item => item.ReferencedTableId).OnDelete(DeleteBehavior.Cascade);
        functionDependency.HasOne(item => item.ReferencedView).WithMany().HasForeignKey(item => item.ReferencedViewId).OnDelete(DeleteBehavior.Cascade);
        functionDependency.HasOne(item => item.ReferencedFunction).WithMany().HasForeignKey(item => item.ReferencedFunctionId).OnDelete(DeleteBehavior.Cascade);
        functionDependency.HasIndex(item => new { item.FunctionId, item.Position }).IsUnique();

        // A readable text that does not depend on the order of the enumeration.
        modelBuilder.Entity<ProcedureParameterDto>().Property(item => item.Direction).HasConversion<string>();

        modelBuilder.Entity<SchemaDto>().HasIndex(item => new { item.DatabaseId, item.Name }).IsUnique();
        modelBuilder.Entity<TableDto>().HasIndex(item => new { item.SchemaId, item.Name }).IsUnique();
        modelBuilder.Entity<ColumnDto>().HasIndex(item => new { item.TableId, item.Name }).IsUnique();
        modelBuilder.Entity<ForeignKeyDto>().HasIndex(item => new { item.TableId, item.Name }).IsUnique();
        modelBuilder.Entity<ForeignKeyColumnDto>().HasIndex(item => new { item.ForeignKeyId, item.Position }).IsUnique();
        modelBuilder.Entity<ViewDto>().HasIndex(item => new { item.SchemaId, item.Name }).IsUnique();
        modelBuilder.Entity<ViewColumnDto>().HasIndex(item => new { item.ViewId, item.Name }).IsUnique();
        modelBuilder.Entity<StoredProcedureDto>().HasIndex(item => new { item.SchemaId, item.Name }).IsUnique();
        modelBuilder.Entity<FunctionDto>().HasIndex(item => new { item.SchemaId, item.Name }).IsUnique();
        modelBuilder.Entity<ProcedureParameterDto>().HasIndex(item => new { item.StoredProcedureId, item.Name }).IsUnique();
    }
}
