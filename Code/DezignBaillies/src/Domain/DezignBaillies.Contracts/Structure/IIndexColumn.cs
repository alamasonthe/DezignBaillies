namespace DezignBaillies.Contracts.Structure;

public interface IIndexColumn
{
    /// <summary>A column of the table or of the view, or null when an expression is indexed.</summary>
    IColumn? Column { get; set; }

    /// <summary>The indexed expression, or null for a column. Also null when the database gives it only in the SQL text of the index.</summary>
    string? Expression { get; set; }
    bool IsDescending { get; set; }
}
