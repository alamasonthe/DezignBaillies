using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;
using DezignBaillies.ViewModels.Comparison;

namespace DezignBaillies.Adapters;

/// <summary>Converts the differences of two databases into rows, with their texts.</summary>
public static class DifferenceAdapter
{
    #region Rows

    public static ComparisonRowViewModel CreateSection(string name, bool isExpanded, int count, string countText)
    {
        return new ComparisonRowViewModel
        {
            Key = name,
            Name = name,
            Count = count,
            HasParts = true,
            IsExpanded = isExpanded,
            Description = $"{name}, {countText}, {GetExpandedText(isExpanded)}"
        };
    }

    /// <param name="any">The object itself, or one of its parts.</param>
    /// <param name="own">The difference of the object itself, or null when only its parts are different.</param>
    public static ComparisonRowViewModel CreateObject(IDatabaseObjectDifference any, IDatabaseObjectDifference? own, int partCount, bool isExpanded, string? reference, string? compared)
    {
        var key = GetObjectKey(any);
        var more = own is null || partCount == 0 ? "" : $", {partCount} more inside";
        var description = $"{key}, {(own is null ? GetCountText(partCount) : GetResultText(own, GetStateText(own.State, reference, compared)))}{more}";
        return new ComparisonRowViewModel
        {
            Difference = own,
            Key = key,
            Name = GetOwnerName(any),
            Level = 1,
            Result = own is null ? "" : GetResultText(own, GetShortStateText(own.State, reference, compared)),
            Count = partCount == 0 ? null : partCount + (own is null ? 0 : 1),
            State = own?.State,
            HasParts = partCount > 0,
            IsExpanded = isExpanded,
            Description = partCount == 0 ? description : $"{description}, {GetExpandedText(isExpanded)}"
        };
    }

    public static ComparisonRowViewModel CreatePart(IDatabaseObjectDifference difference, string? reference, string? compared) => new()
    {
        Difference = difference,
        Differences = [difference],
        Key = GetTitle(difference),
        DatabaseObjectType = DatabaseObjectTypeAdapter.GetName(difference),
        Name = GetName(difference),
        Level = 2,
        Result = GetResultText(difference, GetShortStateText(difference.State, reference, compared)),
        State = difference.State,
        ReferenceSummary = PropertyDifferenceAdapter.GetSummary(difference, true),
        ComparedSummary = PropertyDifferenceAdapter.GetSummary(difference, false),
        Description = $"{GetTitle(difference)}, {GetResultText(difference, GetStateText(difference.State, reference, compared))}"
    };

    public static ComparisonRowViewModel CreateUnreadPart(IUnreadPart part)
    {
        var name = UnreadPartAdapter.GetName(part);
        var result = GetStateText(DifferenceEnum.NotComparable, null, null);
        return new ComparisonRowViewModel
        {
            UnreadPart = part,
            Key = $"Structure {name}",
            Name = name,
            Level = 1,
            Result = result,
            State = DifferenceEnum.NotComparable,
            Description = $"Structure {name}, {result}"
        };
    }

    #endregion

    #region Texts

    /// <summary>Finds the row of an object again, from the object itself or from one of its parts.</summary>
    public static string GetObjectKey(IDatabaseObjectDifference any) => $"{DatabaseObjectTypeAdapter.GetOwnerName(any)} {GetOwnerName(any)}";

    private static string GetResultText(IDatabaseObjectDifference difference, string stateText) =>
        stateText + (difference.IsMinor ? " (minor)" : "");

    /// <summary>Full name of the table, or of the object itself when nothing contains it.</summary>
    public static string GetOwnerName(IDatabaseObjectDifference difference)
    {
        var name = difference.OwnerName ?? GetName(difference);
        return difference.SchemaName is null ? name : $"{difference.SchemaName}.{name}";
    }

    public static string GetTitle(IDatabaseObjectDifference difference) => difference.OwnerName is null
        ? $"{DatabaseObjectTypeAdapter.GetName(difference)} {GetOwnerName(difference)}"
        : $"{DatabaseObjectTypeAdapter.GetName(difference)} {GetName(difference)} of {GetOwnerName(difference)}";

    /// <summary>The content of a constraint replaces the name that the database does not give.</summary>
    public static string GetName(IDatabaseObjectDifference difference) => difference.Name.Length > 0 ? difference.Name : (difference.ReferenceObject ?? difference.ComparedObject) switch
    {
        IUniqueConstraint constraint => $"({string.Join(", ", constraint.Columns.Select(column => column.Name))})",
        ICheckConstraint constraint => constraint.CheckClause ?? "(no name)",
        _ => DatabaseObjectTypeAdapter.GetName(difference)
    };

    /// <summary>Why the object cannot be compared.</summary>
    public static string GetObstacleText(IDatabaseObjectDifference difference) => difference.Obstacle switch
    {
        ObstacleEnum.PartialReading => $"It was not found in the other database, but the reading of the structure may have missed it there. {difference.ReadingReason}".TrimEnd(),
        ObstacleEnum.OutdatedAnalysis => $"It was not found in the other database, but the reading of the structure may have missed it there. {UnreadPartAdapter.GetOutdatedText()}",
        ObstacleEnum.UnknownIdentity => "It has no name of its own and its content was not read, so it cannot be recognized in the other database.",
        _ => "At least one database does not give all its content."
    };

    public static string GetStateText(DifferenceEnum state, string? reference, string? compared) => state switch
    {
        DifferenceEnum.OnlyInReference => $"Only in {reference}",
        DifferenceEnum.OnlyInCompared => $"Only in {compared}",
        DifferenceEnum.Different => "Different",
        _ => "Cannot be compared"
    };

    public static string GetShortStateText(DifferenceEnum state, string? reference, string? compared) =>
        GetStateText(state, Shorten(reference), Shorten(compared));

    /// <summary>Similar databases often differ only by the end of their names, so the middle is removed.</summary>
    public static string? Shorten(string? name) => name is { Length: > 24 } ? $"{name[..10]}…{name[^13..]}" : name;

    /// <summary>All the numbers of the page count differences, so they can be added and compared.</summary>
    public static string GetCountText(int count) => count == 1 ? "1 difference" : $"{count} differences";

    private static string GetExpandedText(bool isExpanded) => isExpanded ? "expanded" : "collapsed";

    #endregion
}
