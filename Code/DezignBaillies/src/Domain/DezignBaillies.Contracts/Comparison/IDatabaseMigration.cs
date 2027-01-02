namespace DezignBaillies.Contracts.Comparison;

/// <summary>What must change in the compared database so that it becomes like the reference.</summary>
public interface IDatabaseMigration
{
    /// <summary>The database that serves as the model.</summary>
    string ReferenceName { get; set; }

    /// <summary>The database to change.</summary>
    string ComparedName { get; set; }

    /// <summary>End of the analysis that was compared, or null when it is unknown.</summary>
    DateTimeOffset? ReferenceAnalyzedAt { get; set; }

    DateTimeOffset? ComparedAnalyzedAt { get; set; }

    /// <summary>The whole result, because a change can also concern objects that are identical or that were not chosen.</summary>
    IDatabaseComparison Comparison { get; set; }

    /// <summary>The differences that the user chose, in the order of the result.</summary>
    IList<IDatabaseObjectDifference> Differences { get; set; }
}
