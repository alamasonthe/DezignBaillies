namespace DezignBaillies.Contracts.Databases;

public interface ISchema
{
    public int? Id { get; set; }
    public string Name { get; set; }
    public IList<ITable> Tables { get; set; }
}
