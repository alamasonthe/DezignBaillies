using DezignBaillies.Contracts.Comparison;

namespace DezignBaillies.Application.Comparison;

public class Migration : IMigration
{
    public required string ReferenceName { get; set; }
    public required string ComparedName { get; set; }
    public DateTimeOffset? ReferenceAnalyzedAt { get; set; }
    public DateTimeOffset? ComparedAnalyzedAt { get; set; }
    public required IDatabaseComparison Comparison { get; set; }
    public IList<IDifference> Differences { get; set; } = [];
}
