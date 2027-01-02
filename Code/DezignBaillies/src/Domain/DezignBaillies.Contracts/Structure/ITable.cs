namespace DezignBaillies.Contracts.Structure;

public interface ITable : ISpecificDetails
{
    /// <summary>Text that precedes the name to reach the object by SQL, for example "dbo". Null when the type of database has none.</summary>
    public string? SchemaName { get; set; }
    public string Name { get; set; }

    public IList<IColumn> Columns { get; set; }
    public IPrimaryKey? PrimaryKey { get; set; }
    public IList<IForeignKey> ForeignKeys { get; set; }
    public IList<IIndex> Indexes { get; set; }
    public IList<IUniqueConstraint> UniqueConstraints { get; set; }
    public IList<ICheckConstraint> CheckConstraints { get; set; }
    public IList<ITrigger> Triggers { get; set; }
}
