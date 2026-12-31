namespace DezignBaillies.Contracts.Contributions;

/// <summary>Contribution that runs a query in a database. It belongs to the module that knows the connection settings of this database.</summary>
public interface ISqlExecution
{
    /// <summary>Runs one query that only reads. The database refuses a change when its type offers this protection.</summary>
    /// <param name="maximumTextLength">A longer value is cut. A binary value is replaced by its size.</param>
    /// <param name="maximumDuration">Duration of the query, without the connection, because the user may have to sign in.</param>
    /// <exception cref="InvalidDataException">The settings are not valid. The message is for the user.</exception>
    /// <exception cref="InvalidOperationException">The connection or the query failed. The message is for the user, and never contains a value of the database.</exception>
    /// <exception cref="TimeoutException">The query was too long.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled the query.</exception>
    Task<IQueryResult> ReadAsync(string connectionSettingsJson, string query, int maximumTextLength, TimeSpan maximumDuration, CancellationToken cancellationToken);
}
