using DezignBaillies.Application;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;

namespace TestSupport;

/// <summary>Each reading waits for its answer, as with a slow database.</summary>
public class SqlExecutionServiceStub : ISqlExecutionService
{
    public int MaximumRowCount { get; set; } = 3;

    public IList<(string Name, TaskCompletionSource<(IQueryResult?, string?)> Answer, CancellationToken Token)> Readings { get; set; } = [];

    public string Names => string.Join(' ', Readings.Select(reading => reading.Name));

    public Task<(IQueryResult? Result, string? ErrorMessage)> ReadFirstRowsAsync(IDatabase database, string schemaName, string name, CancellationToken cancellationToken)
    {
        var answer = new TaskCompletionSource<(IQueryResult?, string?)>();
        cancellationToken.Register(() => answer.TrySetCanceled(cancellationToken));
        Readings.Add((name, answer, cancellationToken));
        return answer.Task;
    }

    /// <summary>Gives the answer to the last reading.</summary>
    public void Answer(IList<string> columnNames, params IList<string?>[] rows) => Readings[^1].Answer.SetResult((new EntityFactory().CreateQueryResult(columnNames, [.. rows]), null));
}
