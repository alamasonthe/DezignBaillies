using DezignBaillies.Contracts.Interfaces;

namespace DezignBaillies.Application.Entities;

public class EntityFactory : IEntityFactory
{
    public IDatabaseSchema CreateDatabaseSchema(int? id, string name, IList<ITable> tables)
    {
        return new DatabaseSchema
        {
            Id = id,
            Name = name,
            Tables = new List<ITable>(tables)
        };
    }

    public ITable CreateTable(
        string schemaName,
        string name,
        IList<IColumn> columns,
        IPrimaryKey? primaryKey,
        IList<IForeignKey> foreignKeys)
    {
        return new Table
        {
            SchemaName = schemaName,
            Name = name,
            Columns = new List<IColumn>(columns),
            PrimaryKey = primaryKey,
            ForeignKeys = new List<IForeignKey>(foreignKeys)
        };
    }

    public IColumn CreateColumn(string name, string dataType, bool isNullable)
    {
        return new Column
        {
            Name = name,
            DataType = dataType,
            IsNullable = isNullable
        };
    }

    public IPrimaryKey CreatePrimaryKey(string? name, IList<IColumn> columns)
    {
        return new PrimaryKey
        {
            Name = name,
            Columns = new List<IColumn>(columns)
        };
    }

    public IForeignKey CreateForeignKey(
        string name,
        ITable referencedTable,
        IList<(IColumn SourceColumn, IColumn ReferencedColumn)> columnPairs)
    {
        return new ForeignKey
        {
            Name = name,
            ReferencedTable = referencedTable,
            ColumnPairs = new List<(IColumn SourceColumn, IColumn ReferencedColumn)>(columnPairs)
        };
    }
}
