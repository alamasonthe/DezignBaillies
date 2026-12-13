namespace DezignBaillies.Contracts.Interfaces;

public interface IDatabaseSchema
{
    public int? Id { get; set; }
    public string Name { get; set; }
    public IList<ITable> Tables { get; set; }
}
