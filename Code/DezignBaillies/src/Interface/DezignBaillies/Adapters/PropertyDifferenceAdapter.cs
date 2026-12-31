using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Dtos;

namespace DezignBaillies.Adapters;

/// <summary>Converts the properties of a difference into the lines of a table.</summary>
public static class PropertyDifferenceAdapter
{
    /// <param name="difference">The object that has this property.</param>
    public static ComparisonPropertyDto Create(IPropertyDifference property, IDifference difference, string referenceName, string comparedName)
    {
        var reference = GetValueText(property.ReferenceValue, property.IsReferenceRead, difference.State == DifferenceEnum.OnlyInCompared);
        var compared = GetValueText(property.ComparedValue, property.IsComparedRead, difference.State == DifferenceEnum.OnlyInReference);

        // Everything is different in an object of only one database, so nothing stands out.
        var isDifferent = property.State == PropertyStateEnum.Different && difference.State is not (DifferenceEnum.OnlyInReference or DifferenceEnum.OnlyInCompared);
        return new ComparisonPropertyDto
        {
            Name = property.Name,
            ReferenceText = reference,
            ComparedText = compared,
            IsDifferent = isDifferent,
            Description = $"{property.Name}{(isDifferent ? ", different" : "")}. {referenceName}: {reference}. {comparedName}: {compared}."
        };
    }

    /// <summary>One side of a difference in a few words, for example "nvarchar(200), required".</summary>
    public static string GetSummary(IDifference difference, bool isReference)
    {
        if (difference.State == (isReference ? DifferenceEnum.OnlyInCompared : DifferenceEnum.OnlyInReference))
            return "None";

        // What identifies the object is always told. The rest is told when it differs, or when it says something about a new object.
        var isInBoth = difference.State is DifferenceEnum.Different or DifferenceEnum.NotComparable;
        var texts = difference.Properties
            .Where(property => property.Name is "Type" or "Accepts NULL" or "Fields" || (isInBoth ? property.State != PropertyStateEnum.Same : IsUsefulAlone(property)))
            .Select(property => GetShortText(property, isReference)).ToList();
        return texts.Count == 0 ? "Exists" : string.Join(", ", texts);
    }

    private static bool IsUsefulAlone(IPropertyDifference property) => !property.IsText && property.Name is not ("Name" or "SQL text")
        && (property.ReferenceValue ?? property.ComparedValue) is not (null or "No");

    private static string GetShortText(IPropertyDifference property, bool isReference)
    {
        var value = isReference ? property.ReferenceValue : property.ComparedValue;
        if (!(isReference ? property.IsReferenceRead : property.IsComparedRead))
            return $"{property.Name}: Not read";
        if (property.IsText || property.Name == "SQL text")
            return value is null ? "No SQL text" : "Different SQL text";

        // The lines and the end of a long expression are in the details.
        var text = value is null ? "None" : string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > 80)
            text = $"{text[..79]}…";
        return (property.Name, text) switch
        {
            ("Accepts NULL", "Yes") => "accepts NULL",
            ("Accepts NULL", "No") => "required",
            ("Unique", "Yes") => "unique",
            ("Unique", "No") => "not unique",
            ("Type" or "Fields" or "Condition" or "Moment", _) => text,
            _ => $"{property.Name}: {text}"
        };
    }

    private static string GetValueText(string? value, bool isRead, bool isMissing) =>
        isMissing ? "" : isRead ? value ?? "None" : "Not read";

    /// <summary>Without any text, "Not read" is enough.</summary>
    public static bool HasText(IPropertyDifference property) => property.ReferenceValue is not null || property.ComparedValue is not null;
}
