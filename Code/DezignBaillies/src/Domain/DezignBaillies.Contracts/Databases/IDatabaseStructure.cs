namespace DezignBaillies.Contracts.Databases;

public interface IDatabaseStructure
{
    IList<ISchema> Schemas { get; set; }

    /// <summary>How each part was read. A part is absent when the analysis was made by a version that did not know it.</summary>
    IDictionary<StructureKindEnum, IStructureReading> Readings { get; set; }
}
