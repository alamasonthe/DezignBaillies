using DezignBaillies.Contracts.Comparison;

namespace DezignBaillies.Application.Comparison;

public class DatabaseComparison : IDatabaseComparison
{
    public IList<IDifference> Differences { get; set; } = [];
    public IList<IDifference> UnreadParts { get; set; } = [];
    public bool IsReferenceOutdated { get; set; }
    public bool IsComparedOutdated { get; set; }
}
