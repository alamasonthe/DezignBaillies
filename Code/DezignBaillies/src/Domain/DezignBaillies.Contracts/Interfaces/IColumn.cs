namespace DezignBaillies.Contracts.Interfaces;

public interface IColumn
{
    string Name { get; set; }
    string DataType { get; set; }
    bool IsNullable { get; set; }
}
