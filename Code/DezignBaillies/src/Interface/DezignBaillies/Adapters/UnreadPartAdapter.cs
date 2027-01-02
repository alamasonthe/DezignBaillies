using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Dtos;

namespace DezignBaillies.Adapters;

/// <summary>Says in words what an analysis did not read.</summary>
public static class UnreadPartAdapter
{
    public static string GetOutdatedText() => "The saved analysis is older than this feature. Analyze the database again.";

    public static string GetExplanation() => "At least one analysis did not read all of them. Differences may be missing here.";

    public static string GetName(IUnreadPart part) => part.SpecificDatabaseObjectTypePluralName ?? part.Part switch
    {
        StructureKindEnum.StoredProcedures => "Stored procedures",
        StructureKindEnum.ColumnDefaults => "Default values",
        StructureKindEnum.ComputedColumns => "Computed columns",
        StructureKindEnum.AutoIncrements => "Auto-increment columns",
        StructureKindEnum.ForeignKeyRules => "ON DELETE and ON UPDATE",
        StructureKindEnum.UniqueConstraints => "Unique constraints",
        StructureKindEnum.CheckConstraints => "Check constraints",
        StructureKindEnum.SpecificDatabaseObjects => "Other objects of this type of database",
        StructureKindEnum.SpecificDatabaseObjectProperties => "Other details of the tables and of their columns, keys and indexes",
        _ => part.Part.ToString()
    };

    /// <summary>How each analysis read this part.</summary>
    public static ComparisonPropertyDto CreateDto(IUnreadPart part, string referenceName, string comparedName)
    {
        var reference = GetReadingText(part.Reference, part.IsReferenceOutdated);
        var compared = GetReadingText(part.Compared, part.IsComparedOutdated);
        return new ComparisonPropertyDto
        {
            Name = "Reading",
            ReferenceText = reference,
            ComparedText = compared,
            Description = $"Reading. {referenceName}: {reference}. {comparedName}: {compared}."
        };
    }

    private static string GetReadingText(IStructureReading reading, bool isOutdated)
    {
        var reason = isOutdated ? GetOutdatedText() : reading.Reason;
        return reading.State switch
        {
            ReadingStateEnum.Complete => "Complete",
            ReadingStateEnum.Partial => $"Partly read. {reason}".TrimEnd(),
            _ => $"Not read. {reason}".TrimEnd()
        };
    }
}
