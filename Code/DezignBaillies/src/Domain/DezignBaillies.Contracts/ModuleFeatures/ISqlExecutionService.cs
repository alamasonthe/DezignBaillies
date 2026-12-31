using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts.ModuleFeatures;

public interface ISqlExecutionService
{
    /// <summary>Largest number of rows that are read.</summary>
    int MaximumRowCount { get; set; }

    /// <summary>Reads the first rows of a table or of a view, in the background. The rows are never saved.</summary>
    /// <returns>The rows, or the reason of the failure for the user.</returns>
    /// <exception cref="OperationCanceledException">The caller cancelled the reading.</exception>
    Task<(IQueryResult? Result, string? ErrorMessage)> ReadFirstRowsAsync(IDatabase database, string schemaName, string name, CancellationToken cancellationToken);
}
