using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Sql;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Services;

/// <summary>Gives what the right panel shows for a table or a view: its creation script and its first rows.</summary>
public class ObjectContentService(ISqlSyntaxService syntaxes, ISqlExecutionService executions, ILogger logger)
{
    /// <returns>The script, or the reason why there is none.</returns>
    public (string? Script, string? Error) WriteTableCreation(IDatabase database, ITable table, IDatabaseStructure structure)
    {
        try
        {
            return syntaxes.GetSyntax(database)?.WriteTableCreation(table, structure) is { } script ? (script, null)
                : (null, "The modules that are loaded cannot write the SQL of this table.");
        }
        catch (Exception error)
        {
            // A module can fail with any type of exception.
            logger.Log(LogLevelEnum.Error, $"The SQL of the table '{(table.SchemaName is null ? table.Name : $"{table.SchemaName}.{table.Name}")}' of database '{database.Name}' could not be written: {error}");
            return (null, "The SQL of this table could not be written. The details are in the log file of the application.");
        }
    }

    public int MaximumRowCount => executions.MaximumRowCount;

    /// <returns>The rows, or the reason of the failure.</returns>
    /// <exception cref="OperationCanceledException">The caller cancelled the reading.</exception>
    public Task<(IQueryResult? Result, string? ErrorMessage)> ReadFirstRowsAsync(IDatabase database, string? schemaName, string name, CancellationToken cancellationToken) =>
        executions.ReadFirstRowsAsync(database, schemaName, name, cancellationToken);
}
