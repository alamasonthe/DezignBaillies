using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Structure;

namespace SQLite.Migrations;

/// <summary>Says in words what the comparison found, for the comments of the script.</summary>
internal static class DifferenceText
{
    /// <summary>For example "Primary key".</summary>
    internal static string GetDatabaseObjectType(IDatabaseObjectDifference difference) => difference.DatabaseObjectType switch
    {
        DatabaseObjectTypeEnum.PrimaryKey => "Primary key",
        DatabaseObjectTypeEnum.ForeignKey => "Foreign key",
        DatabaseObjectTypeEnum.UniqueConstraint => "Unique constraint",
        DatabaseObjectTypeEnum.CheckConstraint => "Check constraint",
        DatabaseObjectTypeEnum.Procedure => "Stored procedure",
        DatabaseObjectTypeEnum.SpecificDatabaseObject => difference.SpecificDatabaseObjectType!,
        _ => difference.DatabaseObjectType.ToString()
    };

    /// <summary>SQLite does not give the name of all the constraints. Their content then tells which one it is.</summary>
    internal static string GetName(IDatabaseObjectDifference difference) => difference.Name.Length > 0 ? difference.Name : (difference.ReferenceObject ?? difference.ComparedObject) switch
    {
        IUniqueConstraint constraint => $"({string.Join(", ", constraint.Columns.Select(column => column.Name))})",
        ICheckConstraint constraint => constraint.CheckClause ?? "(no name)",
        _ => GetDatabaseObjectType(difference)
    };

    /// <summary>Why the comparison is impossible.</summary>
    internal static string GetObstacle(IDatabaseObjectDifference difference) => difference.Obstacle switch
    {
        ObstacleEnum.PartialReading => $"It was not found in the other database, but the reading of the structure may have missed it there. {difference.ReadingReason}".TrimEnd(),
        ObstacleEnum.OutdatedAnalysis => "It was not found in the other database, but the reading of the structure may have missed it there. The saved structure is older than this feature. Read the structure of the database again.",
        ObstacleEnum.UnknownIdentity => "It has no name of its own and its content was not read, so it cannot be recognized in the other database.",
        _ => "At least one database does not give all its content."
    };

    /// <summary>The part, and what this means for the script.</summary>
    internal static string GetUnreadPart(IUnreadPart part)
    {
        var name = part.SpecificDatabaseObjectTypePluralName ?? part.Part switch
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
        return $"{name}: At least one structure was not read completely. Differences may be missing here.";
    }

    /// <summary>A property of a table in both databases, or null where it is absent.</summary>
    internal static (string Name, string? Reference, string? Compared) GetTableProperty(IPropertyDifference property, IDatabaseObjectDifference difference)
    {
        if (property.Property == ComparedPropertyEnum.ColumnOrder)
            return ("Column order", GetColumns(difference.ReferenceObject), GetColumns(difference.ComparedObject));

        var (reference, compared) = (property.ReferenceItem as ISpecificDatabaseObjectProperty, property.ComparedItem as ISpecificDatabaseObjectProperty);
        return ((reference ?? compared)!.Name, reference?.Value, compared?.Value);
    }

    private static string GetColumns(object? table) => string.Join(", ", ((ITable)table!).Columns.Select(column => column.Name));
}
