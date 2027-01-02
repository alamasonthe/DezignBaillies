using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.Dtos;

namespace DezignBaillies.Adapters;

/// <summary>Says in words what an analysis did not read.</summary>
public static class UnreadPartAdapter
{
    public static string GetOutdatedText() => "The saved structure is older than this feature. Read the structure of the database again.";

    public static string GetExplanation() => "At least one structure was not read completely. Differences may be missing here.";

    public static string GetName(IUnreadPart part) => part.SpecificDatabaseObjectTypePluralName ?? part.Part switch
    {
        StructureKindEnum.Procedures => "Stored procedures",
        StructureKindEnum.ColumnDefaults => "Default values",
        StructureKindEnum.GeneratedColumns => "Computed columns",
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
        var reference = GetReadingText(part.ReferenceState, part.ReferenceReason, part.IsReferenceOutdated);
        var compared = GetReadingText(part.ComparedState, part.ComparedReason, part.IsComparedOutdated);
        return new ComparisonPropertyDto
        {
            Name = "Reading",
            ReferenceText = reference,
            ComparedText = compared,
            Description = $"Reading. {referenceName}: {reference}. {comparedName}: {compared}."
        };
    }

    private static string GetReadingText(ReadingStateEnum state, string? ownReason, bool isOutdated)
    {
        var reason = isOutdated ? GetOutdatedText() : ownReason;
        return state switch
        {
            ReadingStateEnum.Complete => "Complete",
            ReadingStateEnum.Partial => $"Partly read. {reason}".TrimEnd(),
            _ => $"Not read. {reason}".TrimEnd()
        };
    }
}
