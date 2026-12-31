using DezignBaillies.Contracts.Comparison;

namespace DezignBaillies.Adapters;

/// <summary>Says in words what the compared objects are.</summary>
public static class ObjectTypeAdapter
{
    /// <summary>For example "Primary key".</summary>
    public static string GetName(IDifference difference) => difference.SpecificKind?.Name ?? GetName(difference.ObjectType);

    private static string GetName(ObjectTypeEnum type) => type switch
    {
        ObjectTypeEnum.PrimaryKey => "Primary key",
        ObjectTypeEnum.ForeignKey => "Foreign key",
        ObjectTypeEnum.UniqueConstraint => "Unique constraint",
        ObjectTypeEnum.CheckConstraint => "Check constraint",
        ObjectTypeEnum.StoredProcedure => "Stored procedure",
        _ => type.ToString()
    };

    /// <summary>The type of the table or of the view that contains the object, or of the object itself.</summary>
    public static string GetOwnerName(IDifference difference) => difference.OwnerType is { } type ? GetName(type) : GetName(difference);

    /// <summary>Title of the section that contains the object, for example "Tables" for a table and for its columns.</summary>
    public static string GetSectionTitle(IDifference difference) => (difference.OwnerType ?? difference.ObjectType) switch
    {
        ObjectTypeEnum.Table => "Tables",
        ObjectTypeEnum.View => "Views",
        ObjectTypeEnum.StoredProcedure => "Stored procedures",
        ObjectTypeEnum.Function => "Functions",
        _ => difference.SpecificKind?.PluralName ?? ""
    };
}
