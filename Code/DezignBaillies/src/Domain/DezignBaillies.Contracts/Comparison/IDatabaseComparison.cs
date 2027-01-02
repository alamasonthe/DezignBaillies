using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts.Comparison;

public interface IDatabaseComparison
{
    IDatabaseStructure Reference { get; set; }
    IDatabaseStructure Compared { get; set; }

    /// <summary>By type, schema and name, each table before its own objects. The identical objects are absent.</summary>
    IList<IDatabaseObjectDifference> Differences { get; set; }

    /// <summary>The parts of the structures that at least one analysis did not read completely. A part never seems identical because of that.</summary>
    IList<IUnreadPart> UnreadParts { get; set; }

    /// <summary>The analysis was saved before the application could read everything that it reads now. A new analysis completes it.</summary>
    bool IsReferenceOutdated { get; set; }

    bool IsComparedOutdated { get; set; }
}
