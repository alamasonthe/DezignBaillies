namespace DezignBaillies.Contracts.Interfaces;

public interface IDatabaseSchema
{
    string Name { get; set; }
    IList<ITable> Tables { get; set; }
}
