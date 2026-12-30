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

    private static string GetValueText(string? value, bool isRead, bool isMissing) =>
        isMissing ? "" : isRead ? value ?? "None" : "Not read";

    /// <summary>Without any text, "Not read" is enough.</summary>
    public static bool HasText(IPropertyDifference property) => property.ReferenceValue is not null || property.ComparedValue is not null;
}
