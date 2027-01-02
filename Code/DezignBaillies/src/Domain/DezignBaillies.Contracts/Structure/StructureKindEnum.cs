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

    /// <summary>The objects that the domain does not describe. Each of their types then has its own reading.</summary>
    SpecificDatabaseObjects,

    /// <summary>The characteristics of the tables, of their columns, keys, constraints and indexes that the domain does not describe.</summary>
    SpecificDatabaseObjectProperties
}
