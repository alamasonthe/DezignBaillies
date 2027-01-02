namespace DezignBaillies.Contracts.Comparison;

/// <summary>What a compared object is. All the types of databases have these ones, except the last one.</summary>
public enum DatabaseObjectTypeEnum
{
    Table,
    Column,
    PrimaryKey,
    ForeignKey,
    UniqueConstraint,
    CheckConstraint,
    Index,
    Trigger,
    View,
    StoredProcedure,
    Function,

    /// <summary>An object of a specific kind. Only the module that read it knows what it is.</summary>
    Specific
}
