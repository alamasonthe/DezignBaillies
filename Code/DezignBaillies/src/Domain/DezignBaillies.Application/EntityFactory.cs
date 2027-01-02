using DezignBaillies.Application.Databases;
using DezignBaillies.Application.Display;
using DezignBaillies.Application.ModuleFeatures;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Sql;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Application;

public class EntityFactory : IEntityFactory
{
    public IDatabase CreateDatabase(int? id, string name, string? description,
        IConnectionSettings? connectionSettings, DateTimeOffset? lastAnalyzedAt)
    {
        return new Database
        {
            Id = id,
            Name = name,
            Description = description,
            ConnectionSettings = connectionSettings,
            LastAnalyzedAt = lastAnalyzedAt
        };
    }

    public IConnectionSettings CreateConnectionSettings(string contributionId, string? connectionSettingsJson)
    {
        return new ConnectionSettings
        {
            ContributionId = contributionId,
            ConnectionSettingsJson = connectionSettingsJson
        };
    }

    public IDatabaseStructure CreateDatabaseStructure(
        IList<ITable> tables,
        IList<IView> views,
        IList<IStoredProcedure> storedProcedures,
        IList<IFunction> functions)
    {
        return new DatabaseStructure
        {
            Tables = new List<ITable>(tables),
            Views = new List<IView>(views),
            StoredProcedures = new List<IStoredProcedure>(storedProcedures),
            Functions = new List<IFunction>(functions)
        };
    }

    public ITable CreateTable(
        string? schemaName,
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

    public IDependencies CreateDependencies(
        IList<ITable> tables,
        IList<IView> views,
        IList<IStoredProcedure> storedProcedures,
        IList<IFunction> functions)
    {
        return new Dependencies
        {
            Tables = new List<ITable>(tables),
            Views = new List<IView>(views),
            StoredProcedures = new List<IStoredProcedure>(storedProcedures),
            Functions = new List<IFunction>(functions)
        };
    }

    public IIndex CreateIndex(string name, bool isUnique, IList<IIndexColumn> columns)
    {
        return new Structure.Index { Name = name, IsUnique = isUnique, Columns = new List<IIndexColumn>(columns) };
    }

    public IIndexColumn CreateIndexColumn(IColumn? column, string? expression, bool isDescending)
    {
        return new IndexColumn { Column = column, Expression = expression, IsDescending = isDescending };
    }

    public IUniqueConstraint CreateUniqueConstraint(string? name, IList<IColumn> columns)
    {
        return new UniqueConstraint { Name = name, Columns = new List<IColumn>(columns) };
    }

    public ICheckConstraint CreateCheckConstraint(string? name, string? expression)
    {
        return new CheckConstraint { Name = name, CheckClause = expression };
    }

    public ITrigger CreateTrigger(string name, TriggerTimingEnum? timing, IList<TriggerEventEnum> events, string? definition)
    {
        return new Trigger { Name = name, Timing = timing, Events = new List<TriggerEventEnum>(events), Definition = definition };
    }

    public IStructureReading CreateStructureReading(ReadingStateEnum state, string? reason)
    {
        return new StructureReading { State = state, Reason = reason };
    }

    public ISpecificDatabaseObjectReading CreateSpecificDatabaseObjectReading(string specificDatabaseObjectType, string pluralName, ReadingStateEnum state, string? reason)
    {
        return new SpecificDatabaseObjectReading { SpecificDatabaseObjectType = specificDatabaseObjectType, SpecificDatabaseObjectTypePluralName = pluralName, State = state, Reason = reason };
    }

    public ISpecificDatabaseObject CreateSpecificDatabaseObject(string specificDatabaseObjectType, string? schemaName, string name, IList<ISpecificDatabaseObjectProperty> properties, string? definition)
    {
        return new SpecificDatabaseObject
        {
            SpecificDatabaseObjectType = specificDatabaseObjectType,
            SchemaName = schemaName,
            Name = name,
            Properties = new List<ISpecificDatabaseObjectProperty>(properties),
            Definition = definition
        };
    }

    public ISpecificDatabaseObjectProperty CreateSpecificDatabaseObjectProperty(string name, string? value)
    {
        return new SpecificDatabaseObjectProperty { Name = name, Value = value };
    }

    public IView CreateView(string? schemaName, string name, IList<IColumn> columns, string? definition)
    {
        return new View
        {
            SchemaName = schemaName,
            Name = name,
            Columns = new List<IColumn>(columns),
            Definition = definition
        };
    }

    public IStoredProcedure CreateStoredProcedure(
        string? schemaName,
        string name,
        IList<IProcedureParameter> parameters,
        string? definition)
    {
        return new StoredProcedure
        {
            SchemaName = schemaName,
            Name = name,
            Parameters = new List<IProcedureParameter>(parameters),
            Definition = definition
        };
    }

    public IFunction CreateFunction(string? schemaName, string name, string? definition)
    {
        return new Function { SchemaName = schemaName, Name = name, Definition = definition };
    }

    public IPerspective CreatePerspective(int? id, string name, IList<(string? SchemaName, string TableName)> tables,
        ISet<(string? SchemaName, string TableName, string ColumnName)>? favoriteColumns = null)
    {
        return new Perspective
        {
            Id = id,
            Name = name,
            Tables = new List<(string? SchemaName, string TableName)>(tables),
            FavoriteColumns = new HashSet<(string? SchemaName, string TableName, string ColumnName)>(favoriteColumns ?? new HashSet<(string? SchemaName, string TableName, string ColumnName)>())
        };
    }

    public IDisplayModel CreateDisplayModel(int id, string name, IDatabase? owner, IList<IDatabase> databases)
    {
        return new DisplayModel { Id = id, Name = name, Owner = owner, Databases = databases };
    }

    public IDisplaySettings CreateDisplaySettings(DiagramLayoutEnum layout, bool showTypes, IList<ColumnMarkEnum> marks, ColumnDisplayEnum columnDisplay)
    {
        return new DisplaySettings { Layout = layout, ShowTypes = showTypes, Marks = marks, ColumnDisplay = columnDisplay };
    }

    public IProcedureParameter CreateProcedureParameter(string name, string dataType, ParameterDirectionEnum direction)
    {
        return new ProcedureParameter
        {
            Name = name,
            DataType = dataType,
            Direction = direction
        };
    }

    public IQueryResult CreateQueryResult(IList<string> columnNames, IList<IList<string?>> rows)
    {
        return new QueryResult { ColumnNames = columnNames, Rows = rows };
    }
}
