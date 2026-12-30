using DezignBaillies.Contracts.Databases;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.EF;

internal static class DatabaseQueryExtensions
{
    // DbSet already has a method named FindAsync. The location of the application database may have changed since the database was read.
    internal static async Task<DatabaseDto> FindSavedAsync(this IQueryable<DatabaseDto> databases, IDatabase database, CancellationToken cancellationToken) =>
        await databases.SingleOrDefaultAsync(item => item.Id == database.Id && item.Name == database.Name, cancellationToken)
            ?? throw new InvalidOperationException("The database is no longer in the application database.");
}
