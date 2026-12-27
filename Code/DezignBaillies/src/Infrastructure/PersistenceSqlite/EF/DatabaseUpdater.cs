using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace PersistenceSqlite.EF;

/// <summary>Creates the database file, or copies it and applies the missing migrations.</summary>
internal class DatabaseUpdater(ApplicationDbContext context, string path, TimeSpan timeout)
{
    /// <returns>The reason why the file is refused, or null when the database is up to date.</returns>
    internal async Task<string?> UpdateAsync()
    {
        var known = context.Database.GetMigrations().ToList();
        var applied = new List<string>();

        if (File.Exists(path))
        {
            applied.AddRange(await context.Database.GetAppliedMigrationsAsync());
            if (applied.Except(known).Any())
                return $"The database '{path}' was created by a newer version of the application.";

            if (applied.Count == 0 && await ContainsOtherTablesAsync())
                return $"The file '{path}' is not a database of this application.";
        }

        if (known.Count == applied.Count)
            return null;

        if (applied.Count > 0)
            await CopyAsync();

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return await MigrateAsync();
    }

    private async Task<bool> ContainsOtherTablesAsync()
    {
        // The tables "__EF..." remain alone when the first creation was interrupted.
        var count = await context.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table' AND substr(name, 1, 4) <> '__EF'").SingleAsync();
        return count > 0;
    }

    private async Task CopyAsync()
    {
        var copyPath = $"{path}.{DateTime.Now:yyyyMMdd-HHmmss}.bak";
        await context.Database.OpenConnectionAsync();
        await using var copy = new SqliteConnection(ApplicationDbContext.GetConnectionString(copyPath));
        await copy.OpenAsync();
        ((SqliteConnection)context.Database.GetDbConnection()).BackupDatabase(copy);
        await context.Database.CloseConnectionAsync();
    }

    private async Task<string?> MigrateAsync()
    {
        // Entity Framework waits without limit when another update has locked the database.
        using var cancellation = new CancellationTokenSource(timeout);
        try
        {
            await context.Database.MigrateAsync(cancellation.Token);
            return null;
        }
        catch (OperationCanceledException)
        {
            return $"The database '{path}' is locked by another update. Close the other instances of the application, then try again.";
        }
    }
}
