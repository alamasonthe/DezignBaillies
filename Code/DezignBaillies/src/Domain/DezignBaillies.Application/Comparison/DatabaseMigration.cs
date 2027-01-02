using DezignBaillies.Contracts.Comparison;

namespace DezignBaillies.Application.Comparison;

public class DatabaseMigration : IDatabaseMigration
{
    public required string ReferenceName { get; set; }
    public required string ComparedName { get; set; }
    public DateTimeOffset? ReferenceAnalyzedAt { get; set; }
    public DateTimeOffset? ComparedAnalyzedAt { get; set; }
    public required IDatabaseComparison Comparison { get; set; }
    public IList<IDatabaseObjectDifference> Differences { get; set; } = [];
}
