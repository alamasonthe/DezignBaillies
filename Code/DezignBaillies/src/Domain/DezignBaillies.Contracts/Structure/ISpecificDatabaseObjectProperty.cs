namespace DezignBaillies.Contracts.Structure;

/// <summary>One characteristic of an object that the domain does not describe. Its module gives the name and the value, already written as the user reads them.</summary>
public interface ISpecificDatabaseObjectProperty
{
    string Name { get; set; }
    string? Value { get; set; }

    /// <summary>False when the value exists but the database does not give it.</summary>
    bool IsReadable { get; set; }

    /// <summary>The value is SQL, so its spacing does not matter.</summary>
    bool IsSql { get; set; }

    /// <summary>A different value has no effect on the data.</summary>
    bool IsMinor { get; set; }

    /// <summary>The name of the object means nothing, for example because the database chose it, so it does not recognize the object. This property is never shown.</summary>
    bool ReplacesName { get; set; }
}
