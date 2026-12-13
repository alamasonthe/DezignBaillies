namespace DezignBaillies.Contracts.Interfaces;

public interface ITable
{
    public string SchemaName { get; set; }
    public string Name { get; set; }
    public IList<IColumn> Columns { get; set; }
    public IPrimaryKey? PrimaryKey { get; set; }
    public IList<IForeignKey> ForeignKeys { get; set; }
}
