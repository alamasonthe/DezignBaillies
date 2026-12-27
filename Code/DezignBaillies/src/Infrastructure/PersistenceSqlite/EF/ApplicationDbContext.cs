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

    public ApplicationDbContext(DbContextOptions options) : base(options)
    {
    }

    public static string GetConnectionString(string path)
    {
        // Without pooling, the file is released as soon as it is no longer used.
        return new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var database = modelBuilder.Entity<DatabaseDto>();
        database.Property(item => item.Name).UseCollation("NOCASE");
        database.HasIndex(item => item.Name).IsUnique();

        // Deleting a database also deletes its whole structure.
        database.HasMany(item => item.Schemas).WithOne().HasForeignKey(item => item.DatabaseId);
        modelBuilder.Entity<SchemaDto>().HasMany(item => item.Tables).WithOne().HasForeignKey(item => item.SchemaId);
        modelBuilder.Entity<TableDto>().HasMany(item => item.Columns).WithOne().HasForeignKey(item => item.TableId);
        modelBuilder.Entity<TableDto>().HasMany(item => item.ForeignKeys).WithOne().HasForeignKey(item => item.TableId);
        modelBuilder.Entity<ForeignKeyDto>().HasOne(item => item.ReferencedTable).WithMany();
        modelBuilder.Entity<ForeignKeyDto>().HasMany(item => item.ColumnPairs).WithOne().HasForeignKey(item => item.ForeignKeyId);

        modelBuilder.Entity<SchemaDto>().HasIndex(item => new { item.DatabaseId, item.Name }).IsUnique();
        modelBuilder.Entity<TableDto>().HasIndex(item => new { item.SchemaId, item.Name }).IsUnique();
        modelBuilder.Entity<ColumnDto>().HasIndex(item => new { item.TableId, item.Name }).IsUnique();
        modelBuilder.Entity<ForeignKeyDto>().HasIndex(item => new { item.TableId, item.Name }).IsUnique();
        modelBuilder.Entity<ForeignKeyColumnDto>().HasIndex(item => new { item.ForeignKeyId, item.Position }).IsUnique();
    }
}
