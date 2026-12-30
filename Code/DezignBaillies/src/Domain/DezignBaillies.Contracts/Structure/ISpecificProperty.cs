namespace DezignBaillies.Contracts.Structure;

/// <summary>One characteristic of an object, already written as the user reads it.</summary>
public interface ISpecificProperty
{
    string Name { get; set; }
    string? Value { get; set; }

    /// <summary>False when the value exists but the database does not give it.</summary>
    bool IsReadable { get; set; }

    /// <summary>The value is SQL, so its spacing does not matter.</summary>
    bool IsSql { get; set; }

    /// <summary>A different value has no effect on the data.</summary>
    bool IsMinor { get; set; }
}
