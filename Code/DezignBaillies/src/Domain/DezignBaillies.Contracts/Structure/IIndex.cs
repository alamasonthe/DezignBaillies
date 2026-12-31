namespace DezignBaillies.Contracts.Structure;

/// <summary>An index created by the user. The ones that the database creates for its keys and unique constraints are not listed.</summary>
public interface IIndex : ISpecificDetails
{
    string Name { get; set; }
    bool IsUnique { get; set; }

    /// <summary>Key columns, in the order of the index. Empty for a kind of index without key, for example a columnstore index.</summary>
    IList<IIndexColumn> Columns { get; set; }

    /// <summary>The index contains only the rows that meet a condition.</summary>
    bool IsFiltered { get; set; }

    /// <summary>The condition alone, without the parentheses around it, or null when the database gives it only in the SQL text.</summary>
    string? FilterExpression { get; set; }

    /// <summary>SQL text, or null when the database does not keep one.</summary>
    string? Definition { get; set; }
}
