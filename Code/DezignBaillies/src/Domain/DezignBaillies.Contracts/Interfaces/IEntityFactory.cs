namespace DezignBaillies.Contracts.Interfaces;

public interface IEntityFactory
{
    public IDatabaseSchema CreateDatabaseSchema(int? id, string name, IList<ITable> tables);

    public ITable CreateTable(
        string schemaName,
        string name,
        IList<IColumn> columns,
        IPrimaryKey? primaryKey,
        IList<IForeignKey> foreignKeys);

    public IColumn CreateColumn(string name, string dataType, bool isNullable);

    public IPrimaryKey CreatePrimaryKey(string? name, IList<IColumn> columns);

    public IForeignKey CreateForeignKey(
        string name,
        ITable referencedTable,
        IList<(IColumn SourceColumn, IColumn ReferencedColumn)> columnPairs);
}
