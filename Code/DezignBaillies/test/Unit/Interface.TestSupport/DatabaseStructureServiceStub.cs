using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Structure;

namespace TestSupport;

public class DatabaseStructureServiceStub : IDatabaseStructureService
{
    public Func<Task<IDatabaseStructure>> Analysis { get; set; } = () => throw new NotSupportedException();
    public IDatabaseStructure Saved { get; set; } = new DatabaseStructure();
    public string? LoadingError { get; set; }
    public Action? Started { get; set; }
    public int CallCount { get; set; }

    public Task<IDatabaseStructure> AnalyzeAsync(IDatabase database, Action started, CancellationToken cancellationToken)
    {
        CallCount++;
        started();
        Started?.Invoke();
        return Analysis();
    }

    public Task<IDatabaseStructure> LoadAsync(IDatabase database) =>
        LoadingError is null ? Task.FromResult(Saved) : throw new InvalidOperationException(LoadingError);
}
