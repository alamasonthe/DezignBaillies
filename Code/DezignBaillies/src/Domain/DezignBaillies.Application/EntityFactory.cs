using DezignBaillies.Application.Databases;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application;

public class EntityFactory : IEntityFactory
{
    public IDatabase CreateDatabase(int? id, string name, string? description,
        IConnectionSettings? connectionSettings, IDatabaseStructure structure)
    {
        return new Database
        {
            Id = id,
            Name = name,
            Description = description,
            ConnectionSettings = connectionSettings,
            Structure = structure
        };
    }

    public IConnectionSettings CreateConnectionSettings(int? id, string name,
        string contributionId, string connectionSettingsJson)
    {
        return new ConnectionSettings
        {
            Id = id,
            Name = name,
            ContributionId = contributionId,
            ConnectionSettingsJson = connectionSettingsJson
        };
    }

    public IDatabaseStructure CreateDatabaseStructure(IList<ISchema> schemas)
    {
        return new DatabaseStructure { Schemas = new List<ISchema>(schemas) };
    }

    public ISchema CreateSchema(int? id, string name, IList<ITable> tables)
    {
        return new Schema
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
