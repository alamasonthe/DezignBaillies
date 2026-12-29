using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class IndexColumn : IIndexColumn
{
    public IColumn? Column { get; set; }
    public string? Expression { get; set; }
    public bool IsDescending { get; set; }
}
