using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class IndexColumn : IIndexColumn
{
    public IColumn? Column { get; set; }
    public string? Expression { get; set; }
    public bool IsDescending { get; set; }
}
