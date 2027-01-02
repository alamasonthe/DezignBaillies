using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Sql;
using DezignBaillies.Contracts.Structure;

namespace DezignBaillies.Contracts;

public interface IEntityFactory
{
    public IDatabase CreateDatabase(int? id, string name, string? description,
        IConnectionSettings? connectionSettings, DateTimeOffset? lastAnalyzedAt);

    public IConnectionSettings CreateConnectionSettings(string contributionId, string? connectionSettingsJson);

    public IDatabaseStructure CreateDatabaseStructure(
        IList<ITable> tables,
        IList<IView> views,
        IList<IProcedure> procedures,
        IList<IFunction> functions);

    public ITable CreateTable(
        string? schemaName,
        string name,
        IList<IColumn> columns,
        IPrimaryKey? primaryKey,
        IList<IForeignKey> foreignKeys);

    public IColumn CreateColumn(string name, string dataType, bool isNullable);

    public IPrimaryKey CreatePrimaryKey(string? name, IList<IColumn> columns);

    public IForeignKey CreateForeignKey(
        string name,
        ITable referencedTable,
        IList<(IColumn ReferencingColumn, IColumn ReferencedColumn)> columnPairs);

    public IIndex CreateIndex(string name, bool isUnique, IList<IIndexColumn> columns);

    public IIndexColumn CreateIndexColumn(IColumn? column, string? expression, bool isDescending);

    public IUniqueConstraint CreateUniqueConstraint(string? name, IList<IColumn> columns);

    public ICheckConstraint CreateCheckConstraint(string? name, string? expression);

    public ITrigger CreateTrigger(string name, TriggerActionTimingEnum? actionTiming, IList<TriggerEventEnum> events, string? definition);

    public IUnreadStructurePart CreateUnreadStructurePart(StructureKindEnum part, ReadingStateEnum state, string? reason);

    public ISpecificDatabaseObjectReading CreateSpecificDatabaseObjectReading(string specificDatabaseObjectType, string pluralName, ReadingStateEnum state, string? reason);

    public ISpecificDatabaseObject CreateSpecificDatabaseObject(string specificDatabaseObjectType, string? schemaName, string name, IList<ISpecificDatabaseObjectProperty> properties, string? definition);

    public ISpecificDatabaseObjectProperty CreateSpecificDatabaseObjectProperty(string name, string? value);

    public IView CreateView(string? schemaName, string name, IList<IColumn> columns, string? definition);

    public IDependencies CreateDependencies(
        IList<ITable> tables,
        IList<IView> views,
        IList<IProcedure> procedures,
        IList<IFunction> functions);

    public IProcedure CreateProcedure(
        string? schemaName,
        string name,
        IList<IRoutineParameter> parameters,
        string? definition);

    public IFunction CreateFunction(string? schemaName, string name, string? definition);

    /// <summary>Without favorite columns, the last value is null.</summary>
    public IPerspective CreatePerspective(int? id, string name, IList<(string? SchemaName, string TableName)> tables,
        ISet<(string? SchemaName, string TableName, string ColumnName)>? favoriteColumns = null);

    /// <param name="owner">The database created with this model, or null when it was removed.</param>
    /// <param name="databases">The databases that use this model.</param>
    public IDisplayModel CreateDisplayModel(int id, string name, IDatabase? owner, IList<IDatabase> databases);

    public IDisplaySettings CreateDisplaySettings(DiagramLayoutEnum layout, bool showTypes, IList<DiagramColumnMarkEnum> marks, DiagramColumnDisplayEnum columnDisplay);

    public IRoutineParameter CreateRoutineParameter(string name, string dataType, RoutineParameterModeEnum mode);

    public IResultSet CreateResultSet(IList<string> columnNames, IList<IList<string?>> rows);
}
