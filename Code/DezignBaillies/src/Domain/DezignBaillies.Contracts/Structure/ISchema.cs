namespace DezignBaillies.Contracts.Structure;

public interface ISchema
{
    public int? Id { get; set; }
    public string Name { get; set; }
    public IList<ITable> Tables { get; set; }
    public IList<IView> Views { get; set; }
    public IList<IStoredProcedure> StoredProcedures { get; set; }
    public IList<IFunction> Functions { get; set; }
}
