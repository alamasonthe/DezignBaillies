using DezignBaillies.Contracts.Sql;


namespace DezignBaillies.Application.ModuleFeatures;

public class ResultSet : IResultSet
{
    public required IList<string> ColumnNames { get; set; }
    public required IList<IList<string?>> Rows { get; set; }
}
