using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace PersistenceSqlite.EF;

internal static class DbUpdateExceptionExtensions
{
    /// <summary>Tells whether a value that must be unique is already used.</summary>
    internal static bool IsDuplicate(this DbUpdateException error)
    {
        var sqliteUniqueConstraint = 2067;
        return error.InnerException is SqliteException sqliteError &&
               sqliteError.SqliteExtendedErrorCode == sqliteUniqueConstraint;
    }
}
