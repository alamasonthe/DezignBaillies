using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Databases;

namespace TestSupport;

public class MigrationServiceStub : IMigrationService
{
    public bool IsAvailable { get; set; } = true;
    public Exception? Error { get; set; }

    public string? WriteScript(IDatabase reference, IDatabase compared, IDatabaseComparison comparison, IList<IDifference> differences) =>
        Error is not null ? throw Error : IsAvailable ? string.Join(',', differences.Select(difference => difference.Name)) : null;
}
