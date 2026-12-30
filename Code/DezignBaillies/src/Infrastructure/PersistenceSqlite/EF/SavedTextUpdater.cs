using System.Data;
using DezignBaillies.Contracts.CrossCutting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PersistenceSqlite.Protection;

namespace PersistenceSqlite.EF;

/// <summary>Encrypts the SQL texts saved by the previous versions, then removes from the file what SQLite keeps of the clear texts.</summary>
internal class SavedTextUpdater(ApplicationDbContext context, ITextProtection protection, ILogger logger)
{
    // The version that SQLite keeps in the file for the application. Zero in a new file and in the ones of the previous versions.
    private static long CleanVersion { get; set; } = 1;

    // Another program can keep the file for a long time, and the application must not wait for it to start.
    private static int LockTimeoutInSeconds { get; set; } = 3;

    internal async Task UpdateAsync()
    {
        await context.Database.OpenConnectionAsync();
        try
        {
            if ((long)(await ReadAsync("PRAGMA user_version"))! >= CleanVersion)
                return;

            foreach (var id in await context.Databases.Where(dto => dto.IsAnalyzed && dto.ProtectedTextKey == null).Select(dto => dto.Id).ToListAsync())
                await ProtectAsync(id);
            await CleanAsync();
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    // Each database is completely converted or not at all. After an interruption, the next start converts the other ones.
    private async Task ProtectAsync(int id)
    {
        // The transaction locks the file before the reading, so two instances cannot convert the same texts.
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var dto = await context.Databases.IncludeStructure().SingleOrDefaultAsync(item => item.Id == id && item.ProtectedTextKey == null);
        if (dto is not null)
        {
            StructureTextProtection.Protect(dto, protection);
            await context.SaveChangesAsync();
        }
        await transaction.CommitAsync();
        context.ChangeTracker.Clear();
    }

    // SQLite keeps the replaced texts in the free space of the file. Without this cleaning, the application works all the same.
    private async Task CleanAsync()
    {
        try
        {
            await ReadAsync("VACUUM");
            if ((long)(await ReadAsync("PRAGMA wal_checkpoint(TRUNCATE)"))! == 0)
            {
                await ReadAsync($"PRAGMA user_version = {CleanVersion}");
                return;
            }
            logger.Log(LogLevelEnum.Warning, "The application database is used by another program, so the old texts will be removed from its free space at the next start.");
        }
        catch (SqliteException error)
        {
            logger.Log(LogLevelEnum.Warning, $"The old texts could not be removed from the free space of the application database. The next start will try again. {error.Message}");
        }
    }

    private async Task<object?> ReadAsync(string sql)
    {
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = LockTimeoutInSeconds;
        return await command.ExecuteScalarAsync();
    }
}
