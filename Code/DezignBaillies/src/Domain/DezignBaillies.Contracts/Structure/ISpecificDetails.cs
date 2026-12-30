namespace DezignBaillies.Contracts.Structure;

/// <summary>An object that every type of database has, but with characteristics that only some of them have.</summary>
public interface ISpecificDetails
{
    /// <summary>A characteristic is absent when the object cannot have it, or when the analysis did not read it.</summary>
    IList<ISpecificProperty> SpecificProperties { get; set; }
}
