using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PersistenceSqlite.EF;

// Used only by the "dotnet ef" command, which does not open the database to create a migration.
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        return new ApplicationDbContext(new DbContextOptionsBuilder().UseSqlite("Data Source=:memory:").Options);
    }
}
