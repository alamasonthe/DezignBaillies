using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Comparison;

public class DatabaseComparison : IDatabaseComparison
{
    public required IDatabaseStructure Reference { get; set; }
    public required IDatabaseStructure Compared { get; set; }
    public IList<IDatabaseObjectDifference> Differences { get; set; } = [];
    public IList<IUnreadPart> UnreadParts { get; set; } = [];
    public bool IsReferenceOutdated { get; set; }
    public bool IsComparedOutdated { get; set; }
}
