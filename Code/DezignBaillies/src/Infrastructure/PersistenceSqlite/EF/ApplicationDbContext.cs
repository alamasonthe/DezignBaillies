using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.EF;

public class ApplicationDbContext : DbContext
{
    public DbSet<DatabaseDto> Databases { get; set; }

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
    }
}
