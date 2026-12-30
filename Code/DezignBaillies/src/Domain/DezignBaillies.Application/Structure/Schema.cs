using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class Schema : ISchema
{
    public int? Id { get; set; }
    public required string Name { get; set; }
    public IList<ITable> Tables { get; set; } = [];
    public IList<IView> Views { get; set; } = [];
    public IList<IStoredProcedure> StoredProcedures { get; set; } = [];
    public IList<IFunction> Functions { get; set; } = [];
}
