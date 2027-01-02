using DezignBaillies.Contracts.Comparison;

namespace DezignBaillies.Adapters;

/// <summary>Says in words what the compared objects are.</summary>
public static class DatabaseObjectTypeAdapter
{
    /// <summary>For example "Primary key".</summary>
    public static string GetName(IDatabaseObjectDifference difference) => difference.SpecificDatabaseObjectType ?? GetName(difference.DatabaseObjectType);

    private static string GetName(DatabaseObjectTypeEnum type) => type switch
    {
        DatabaseObjectTypeEnum.PrimaryKey => "Primary key",
        DatabaseObjectTypeEnum.ForeignKey => "Foreign key",
        DatabaseObjectTypeEnum.UniqueConstraint => "Unique constraint",
        DatabaseObjectTypeEnum.CheckConstraint => "Check constraint",
        DatabaseObjectTypeEnum.Procedure => "Stored procedure",
        _ => type.ToString()
    };

    /// <summary>The type of the table or of the view that contains the object, or of the object itself.</summary>
    public static string GetOwnerName(IDatabaseObjectDifference difference) => difference.OwnerType is { } type ? GetName(type) : GetName(difference);

    /// <summary>Title of the section that contains the object, for example "Tables" for a table and for its columns.</summary>
    public static string GetSectionTitle(IDatabaseObjectDifference difference) => (difference.OwnerType ?? difference.DatabaseObjectType) switch
    {
        DatabaseObjectTypeEnum.Table => "Tables",
        DatabaseObjectTypeEnum.View => "Views",
        DatabaseObjectTypeEnum.Procedure => "Stored procedures",
        DatabaseObjectTypeEnum.Function => "Functions",
        _ => difference.SpecificDatabaseObjectTypePluralName ?? ""
    };
}
