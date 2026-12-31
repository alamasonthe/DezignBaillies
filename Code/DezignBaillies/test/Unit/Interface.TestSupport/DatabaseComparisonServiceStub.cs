using DezignBaillies.Application.Comparison;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Databases;

namespace TestSupport;

public class DatabaseComparisonServiceStub : IDatabaseComparisonService
{
    public IDatabaseComparison? Result { get; set; } = new DatabaseComparison { Reference = new DatabaseStructure(), Compared = new DatabaseStructure() };
    public Exception? Error { get; set; }
    public int CallCount { get; set; }

    public bool CanCompare(IDatabase reference, IDatabase compared) =>
        reference.Id != compared.Id && reference.ConnectionSettings?.ContributionId == compared.ConnectionSettings?.ContributionId;

    public Task<IDatabaseComparison?> CompareAsync(IDatabase reference, IDatabase compared)
    {
        CallCount++;
        return Error is null ? Task.FromResult(Result) : throw Error;
    }

    public IList<(string? ReferenceLine, string? ComparedLine, bool IsDifferent)> CompareLines(string? referenceText, string? comparedText, PropertyStateEnum state) =>
        [(referenceText, comparedText, true)];
}
