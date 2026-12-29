using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Contracts;

public interface IEntityFactory
{
    public IDatabase CreateDatabase(int? id, string name, string? description,
        IConnectionSettings? connectionSettings, DateTimeOffset? lastAnalyzedAt, IDatabaseStructure structure);

    public IConnectionSettings CreateConnectionSettings(string contributionId, string? connectionSettingsJson);

    public IDatabaseStructure CreateDatabaseStructure(IList<ISchema> schemas);

    public ISchema CreateSchema(
        int? id,
        string name,
        IList<ITable> tables,
        IList<IView> views,
        IList<IStoredProcedure> storedProcedures,
        IList<IFunction> functions);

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

    public IIndex CreateIndex(string name, bool isUnique, IList<IIndexColumn> columns);

    public IIndexColumn CreateIndexColumn(IColumn? column, string? expression, bool isDescending);

    public IUniqueConstraint CreateUniqueConstraint(string? name, IList<IColumn> columns);

    public ICheckConstraint CreateCheckConstraint(string? name, string? expression);

    public ITrigger CreateTrigger(string name, TriggerTimingEnum? timing, IList<TriggerEventEnum> events, string? definition);

    public IStructureReading CreateStructureReading(ReadingStateEnum state, string? reason);

    public ISpecificKind CreateSpecificKind(string name, string pluralName, IStructureReading reading, IList<ISpecificObject> objects);

    public ISpecificObject CreateSpecificObject(string schemaName, string name, IList<ISpecificProperty> properties, string? definition);

    public ISpecificProperty CreateSpecificProperty(string name, string? value);

    public IView CreateView(string schemaName, string name, IList<IColumn> columns, string? definition);

    public IDependencies CreateDependencies(
        IList<ITable> tables,
        IList<IView> views,
        IList<IStoredProcedure> storedProcedures,
        IList<IFunction> functions);

    public IStoredProcedure CreateStoredProcedure(
        string schemaName,
        string name,
        IList<IProcedureParameter> parameters,
        string? definition);

    public IFunction CreateFunction(string schemaName, string name, string? definition);

    /// <summary>Without favorite columns, the last value is null.</summary>
    public IPerspective CreatePerspective(int? id, string name, IList<(string SchemaName, string TableName)> tables,
        ISet<(string SchemaName, string TableName, string ColumnName)>? favoriteColumns = null);

    public IProcedureParameter CreateProcedureParameter(string name, string dataType, ParameterDirectionEnum direction);
}
