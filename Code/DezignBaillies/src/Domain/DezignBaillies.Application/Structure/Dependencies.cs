using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class Dependencies : IDependencies
{
    public IList<ITable> Tables { get; set; } = [];
    public IDictionary<ITable, IList<IColumn>?> ColumnUsages { get; set; } = new Dictionary<ITable, IList<IColumn>?>();
    public IList<IView> Views { get; set; } = [];
    public IList<IProcedure> Procedures { get; set; } = [];
    public IList<IFunction> Functions { get; set; } = [];
}
