using Microsoft.Data.Sqlite;

namespace SQLite;

/// <summary>Connects to a SQLite file. Everything is read only, so SQLite itself refuses any change.</summary>
internal static class DatabaseFile
{
    internal static SqliteConnection CreateConnection(ConnectionSettings settings)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = settings.DatabaseFilePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        };
        return new SqliteConnection(builder.ConnectionString);
    }
}
