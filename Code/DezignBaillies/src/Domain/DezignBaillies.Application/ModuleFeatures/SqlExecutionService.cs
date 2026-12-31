using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;

namespace DezignBaillies.Application.ModuleFeatures;

public class SqlExecutionService(IFeatureCatalog catalog, ISqlSyntaxService syntaxes, ILogger logger) : ISqlExecutionService
{
    public int MaximumRowCount { get; set; } = 100;

    public int MaximumTextLength { get; set; } = 1000;

    public TimeSpan MaximumDuration { get; set; } = TimeSpan.FromSeconds(30);

    public async Task<(IQueryResult? Result, string? ErrorMessage)> ReadFirstRowsAsync(IDatabase database, string schemaName, string name, CancellationToken cancellationToken)
    {
        if (database.ConnectionSettings is not { ConnectionSettingsJson: { } json } settings)
            return (null, "The connection settings are missing or cannot be read with this Windows account. Edit the connection to enter them again.");
        if (FindExecution(settings) is not { } execution || syntaxes.GetSyntax(database)?.WriteFirstRowsQuery(schemaName, name, MaximumRowCount) is not { } query)
            return (null, "The modules that are loaded cannot read the data of this type of database.");

        try
        {
            // Some drivers work synchronously, even with their asynchronous methods.
            return (await Task.Run(() => execution.ReadAsync(json, query, MaximumTextLength, MaximumDuration, cancellationToken), cancellationToken), null);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }
        catch (TimeoutException)
        {
            return (null, $"The data was not read, because the database needed more than {MaximumDuration.TotalSeconds:0} seconds.");
        }
        catch (Exception error) when (error is InvalidOperationException or InvalidDataException)
        {
            logger.Log(LogLevelEnum.Error, $"The data of a table or a view of database '{database.Name}' could not be read: {error.Message} ({GetTypes(error)})");
            return (null, error.Message);
        }
        catch (Exception error)
        {
            // The message of an unexpected error can contain a value of the database, so the log only keeps where it happened.
            logger.Log(LogLevelEnum.Error, $"The data of a table or a view of database '{database.Name}' could not be read: {GetTypes(error)}\n{error.StackTrace}");
            return (null, "The data could not be read. The details are in the log file of the application.");
        }
    }

    // Only the module that wrote the connection settings can read them, so the dialect alone is not enough.
    private ISqlExecution? FindExecution(IConnectionSettings settings) => !catalog.DatabaseAnalyses.TryGetValue(settings.ContributionId, out var analysis) ? null
        : catalog.SqlExecutions.Values.FirstOrDefault(entry => entry.ModuleInfo == analysis.ModuleInfo && entry.ContributionInfo.Dialect == analysis.ContributionInfo.Dialect)?.Instance;

    private static string GetTypes(Exception error) => error.InnerException is { } inner ? $"{error.GetType().Name}, {GetTypes(inner)}" : error.GetType().Name;
}
