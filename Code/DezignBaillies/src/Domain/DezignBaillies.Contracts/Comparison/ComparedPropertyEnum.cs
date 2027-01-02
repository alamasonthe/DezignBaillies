namespace DezignBaillies.Contracts.Comparison;

/// <summary>What is compared in an object. The value is in the object itself, under the same name when it has only one.</summary>
public enum ComparedPropertyEnum
{
    Name,
    DataType,
    IsNullable,
    ColumnDefault,
    IsAutoIncrement,
    IsGenerated,
    GenerationExpression,

    /// <summary>The columns of a key or of an index, or their number in a view.</summary>
    Columns,

    /// <summary>The columns of a table have another order. This property is only there when it is different.</summary>
    ColumnOrder,

    /// <summary>One column of a view, which is then the item of the property.</summary>
    ViewColumn,

    /// <summary>One parameter of a procedure, which is then the item of the property.</summary>
    Parameter,

    ReferencedColumns,
    DeleteRule,
    UpdateRule,
    IsUnique,
    FilterExpression,

    /// <summary>The condition of a check constraint.</summary>
    CheckClause,

    /// <summary>The timing and the events of a trigger.</summary>
    Events,

    IsEnabled,
    Definition,

    /// <summary>A characteristic that only its module knows. The item of the property gives its name and its value.</summary>
    SpecificDatabaseObjectProperty
}
