namespace DezignBaillies.Contracts.Interfaces;

public interface IColumn
{
    public string Name { get; set; }
    public string DataType { get; set; }
    public bool IsNullable { get; set; }
}
