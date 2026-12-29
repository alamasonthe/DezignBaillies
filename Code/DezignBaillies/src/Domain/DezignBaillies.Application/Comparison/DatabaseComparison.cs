using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Comparison;

public class DatabaseComparison : IDatabaseComparison
{
    public required IDatabaseStructure Reference { get; set; }
    public required IDatabaseStructure Compared { get; set; }
    public IList<IDifference> Differences { get; set; } = [];
    public IList<IDifference> UnreadParts { get; set; } = [];
    public bool IsReferenceOutdated { get; set; }
    public bool IsComparedOutdated { get; set; }
}
