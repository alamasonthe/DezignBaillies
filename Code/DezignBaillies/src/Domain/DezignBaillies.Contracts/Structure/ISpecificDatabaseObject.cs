namespace DezignBaillies.Contracts.Structure;

/// <summary>A database object that the domain does not describe. Its module gives its type and its properties, and only the module knows what they mean.</summary>
public interface ISpecificDatabaseObject
{
    /// <summary>The type of the object, as its module writes it, for example "Extension".</summary>
    string SpecificDatabaseObjectType { get; set; }

    /// <summary>Text that precedes the name to reach the object by SQL, for example "dbo". Null when the object has none.</summary>
    string? SchemaName { get; set; }

    string Name { get; set; }

    /// <summary>The table that contains the object, or null.</summary>
    ITable? Table { get; set; }

    /// <summary>The view that contains the object, or null.</summary>
    IView? View { get; set; }

    /// <summary>What can be compared, in the order to show. A value that changes with the use of the database does not belong here.</summary>
    IList<ISpecificDatabaseObjectProperty> Properties { get; set; }

    /// <summary>SQL text, or null when the object has none or when the database does not give it.</summary>
    string? Definition { get; set; }

    /// <summary>False when the object has an SQL text that the database does not give, for example because it is encrypted.</summary>
    bool IsDefinitionReadable { get; set; }
}
