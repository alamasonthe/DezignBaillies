namespace DezignBaillies.Contracts.Contributions;

/// <summary>The rows that a query returned, already converted into texts to show.</summary>
public interface IQueryResult
{
    /// <summary>In the order of the query. A name can be empty or appear several times.</summary>
    IList<string> ColumnNames { get; set; }

    /// <summary>One value for each column. NULL is null, which is not the same as an empty text.</summary>
    IList<IList<string?>> Rows { get; set; }
}
