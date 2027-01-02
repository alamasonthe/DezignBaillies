using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application.Structure;

public class Table : ITable
{
    public required string? SchemaName { get; set; }
    public required string Name { get; set; }
    public string? CreatedFor { get; set; }
    public IList<IColumn> Columns { get; set; } = [];
    public IPrimaryKey? PrimaryKey { get; set; }
    public IList<IForeignKey> ForeignKeys { get; set; } = [];
    public IList<IIndex> Indexes { get; set; } = [];
    public IList<IUniqueConstraint> UniqueConstraints { get; set; } = [];
    public IList<ICheckConstraint> CheckConstraints { get; set; } = [];
    public IList<ITrigger> Triggers { get; set; } = [];
    public IList<ISpecificProperty> SpecificProperties { get; set; } = [];
}
