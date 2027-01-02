namespace DezignBaillies.Contracts.Diagrams;

/// <summary>Which columns the tables of a diagram show. The links between the tables are always shown.</summary>
public enum DiagramColumnDisplayEnum
{
    All,

    /// <summary>The columns of the primary key and of the foreign keys, and the columns where a shown link starts.</summary>
    Keys,

    /// <summary>The same columns, and the favorites.</summary>
    KeysAndFavorites,

    /// <summary>The same columns, and the favorites of the perspective in its own tables.</summary>
    KeysAndAllFavorites,

    /// <summary>The same columns, and the ones that the chosen view, stored procedure or function uses.</summary>
    KeysAndUsedColumns,

    /// <summary>Only the name of the tables.</summary>
    None
}
