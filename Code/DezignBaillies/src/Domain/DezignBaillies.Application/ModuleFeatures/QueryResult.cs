using DezignBaillies.Contracts.Sql;


namespace DezignBaillies.Application.ModuleFeatures;

public class QueryResult : IQueryResult
{
    public required IList<string> ColumnNames { get; set; }
    public required IList<IList<string?>> Rows { get; set; }
}
