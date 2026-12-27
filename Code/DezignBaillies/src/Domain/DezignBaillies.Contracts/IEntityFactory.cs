using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts;

public interface IEntityFactory
{
    public IDatabase CreateDatabase(int? id, string name, string? description,
        IConnectionSettings? connectionSettings, IDatabaseStructure structure);

    public IConnectionSettings CreateConnectionSettings(int? id, string name,
        string contributionId, string connectionSettingsJson);

    public IDatabaseStructure CreateDatabaseStructure(IList<ISchema> schemas);

    public ISchema CreateSchema(int? id, string name, IList<ITable> tables);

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
