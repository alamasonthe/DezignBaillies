using DezignBaillies.Contracts.Interfaces;

namespace DezignBaillies.Application.Entities;

public class Table : ITable
{
    public required string SchemaName { get; set; }
    public required string Name { get; set; }
    public IList<IColumn> Columns { get; set; } = [];
    public IPrimaryKey? PrimaryKey { get; set; }
    public IList<IForeignKey> ForeignKeys { get; set; } = [];
}
