namespace DezignBaillies.Contracts.Databases;

public interface ITable : ISpecificDetails
{
    public string SchemaName { get; set; }
    public string Name { get; set; }

    /// <summary>Full name of the table that this one completes, when the database created it and chose its name. Otherwise null.</summary>
    public string? CreatedFor { get; set; }

    public IList<IColumn> Columns { get; set; }
    public IPrimaryKey? PrimaryKey { get; set; }
    public IList<IForeignKey> ForeignKeys { get; set; }
    public IList<IIndex> Indexes { get; set; }
    public IList<IUniqueConstraint> UniqueConstraints { get; set; }
    public IList<ICheckConstraint> CheckConstraints { get; set; }
    public IList<ITrigger> Triggers { get; set; }
}
