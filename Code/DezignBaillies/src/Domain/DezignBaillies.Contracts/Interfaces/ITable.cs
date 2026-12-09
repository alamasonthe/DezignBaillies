namespace DezignBaillies.Contracts.Interfaces;

public interface ITable
{
    string SchemaName { get; set; }
    string Name { get; set; }
    IList<IColumn> Columns { get; set; }
    IPrimaryKey? PrimaryKey { get; set; }
    IList<IForeignKey> ForeignKeys { get; set; }
}
