namespace DezignBaillies.Contracts.Databases;

public interface IDatabaseStructureService
{
    /// <summary>
    /// Analyzes a saved database and saves its structure, without blocking the caller.
    /// Analyses run one after the other, in the order of the calls.
    /// </summary>
    /// <param name="started">Called when the analysis leaves the queue.</param>
    /// <returns>The number of tables.</returns>
    Task<int> AnalyzeAsync(IDatabase database, Action started, CancellationToken cancellationToken);
}
