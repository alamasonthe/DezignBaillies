using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class Dependencies : IDependencies
{
    public IList<ITable> Tables { get; set; } = [];
    public IList<IView> Views { get; set; } = [];
    public IList<IStoredProcedure> StoredProcedures { get; set; } = [];
    public IList<IFunction> Functions { get; set; } = [];
}
