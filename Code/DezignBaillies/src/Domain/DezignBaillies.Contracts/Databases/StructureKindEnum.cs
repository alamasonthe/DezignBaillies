namespace DezignBaillies.Contracts.Databases;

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
    Triggers
}
