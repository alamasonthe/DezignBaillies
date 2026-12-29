namespace DezignBaillies.Contracts.Databases;

/// <summary>
/// A kind of object that does not exist in every type of database, for example the sequences. Each analysis chooses its own kinds and their names.
/// </summary>
public interface ISpecificKind
{
    /// <summary>One object, for example "Sequence". It distinguishes the kinds of a structure.</summary>
    string Name { get; set; }

    /// <summary>Title of a list of these objects, for example "Sequences".</summary>
    string PluralName { get; set; }

    /// <summary>How the objects of this kind were read. A kind without object is still present, because "none" is not "not read".</summary>
    IStructureReading Reading { get; set; }

    IList<ISpecificObject> Objects { get; set; }
}
