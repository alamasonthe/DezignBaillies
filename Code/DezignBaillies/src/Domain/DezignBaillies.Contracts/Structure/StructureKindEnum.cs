namespace DezignBaillies.Contracts.Structure;

/// <summary>The parts of a structure that an analysis can read or not.</summary>
public enum StructureKindEnum
{
    Tables,
    Views,
    StoredProcedures,
    Functions,
    ColumnDefaults,
    ComputedColumns,
    AutoIncrements,
    ForeignKeyRules,
    Indexes,
    UniqueConstraints,
    CheckConstraints,
    Triggers,

    /// <summary>The list of the specific kinds. Each of these kinds then has its own reading.</summary>
    SpecificObjects,

    /// <summary>The characteristics of the tables, of their columns, keys, constraints and indexes that the other types of databases may not have.</summary>
    SpecificProperties
}
