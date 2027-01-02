namespace DezignBaillies.Contracts.Structure;

/// <summary>An object that the domain describes, but that can also have characteristics that the domain does not describe.</summary>
public interface ISpecificDetails
{
    /// <summary>A characteristic is absent when the object cannot have it, or when the analysis did not read it.</summary>
    IList<ISpecificDatabaseObjectProperty> SpecificDatabaseObjectProperties { get; set; }
}
