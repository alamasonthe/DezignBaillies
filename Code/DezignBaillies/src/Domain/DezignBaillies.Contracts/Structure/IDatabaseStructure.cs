namespace DezignBaillies.Contracts.Structure;

public interface IDatabaseStructure
{
    IList<ITable> Tables { get; set; }
    IList<IView> Views { get; set; }
    IList<IStoredProcedure> StoredProcedures { get; set; }
    IList<IFunction> Functions { get; set; }

    /// <summary>How each part was read. A part is absent when the analysis was made by a version that did not know it.</summary>
    IDictionary<StructureKindEnum, IStructureReading> Readings { get; set; }

    /// <summary>The kinds of objects that the other types of databases may not have, in the order to show.</summary>
    IList<ISpecificKind> SpecificKinds { get; set; }

    /// <summary>Why some saved SQL texts cannot be read, or null. The names, the columns and the links do not depend on them.</summary>
    string? TextsError { get; set; }
}
