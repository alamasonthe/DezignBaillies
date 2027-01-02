using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Structure;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.Adapters;

/// <summary>Converts the saved DTOs to a structure of the domain.</summary>
internal class StructureAdapter(IEntityFactory factory)
{
    private IDictionary<int, ITable> _tables = new Dictionary<int, ITable>();
    private IDictionary<int, IView> _views = new Dictionary<int, IView>();
    private IDictionary<int, IStoredProcedure> _storedProcedures = new Dictionary<int, IStoredProcedure>();
    private IDictionary<int, IFunction> _functions = new Dictionary<int, IFunction>();
    private IDictionary<int, IColumn> _columns = new Dictionary<int, IColumn>();
    private IDictionary<int, IColumn> _viewColumns = new Dictionary<int, IColumn>();

    internal IDatabaseStructure ToStructure(DatabaseDto database)
    {
        var structure = factory.CreateDatabaseStructure(
            database.Tables.OrderBy(table => table.Position).Select(ToTable).ToList(),
            database.Views.OrderBy(view => view.Position).Select(ToView).ToList(),
            database.StoredProcedures.OrderBy(procedure => procedure.Position).Select(ToStoredProcedure).ToList(),
            database.Functions.OrderBy(function => function.Position).Select(ToFunction).ToList());

        // A foreign key, a view, a procedure or a function can reference any object, so all of them must exist first.
        foreach (var table in database.Tables)
        {
            foreach (var foreignKey in table.ForeignKeys.OrderBy(dto => dto.Position))
                _tables[table.Id].ForeignKeys.Add(ToForeignKey(foreignKey));
        }

        foreach (var view in database.Views.Where(view => view.AreDependenciesKnown))
            _views[view.Id].Dependencies = ToDependencies(view.Dependencies);
        foreach (var procedure in database.StoredProcedures.Where(procedure => procedure.AreDependenciesKnown))
            _storedProcedures[procedure.Id].Dependencies = ToDependencies(procedure.Dependencies);
        foreach (var function in database.Functions.Where(function => function.AreDependenciesKnown))
            _functions[function.Id].Dependencies = ToDependencies(function.Dependencies);

        foreach (var reading in database.Readings.OrderBy(dto => dto.Kind))
            structure.Readings.Add(reading.Kind, factory.CreateStructureReading(reading.State, reading.Reason));
        foreach (var reading in database.SpecificDatabaseObjectReadings.OrderBy(dto => dto.Position))
        {
            structure.SpecificDatabaseObjectReadings.Add(factory.CreateSpecificDatabaseObjectReading(reading.SpecificDatabaseObjectType, reading.SpecificDatabaseObjectTypePluralName, reading.State, reading.Reason));
            foreach (var item in reading.SpecificDatabaseObjects.OrderBy(dto => dto.Position))
                structure.SpecificDatabaseObjects.Add(ToSpecificDatabaseObject(item, reading.SpecificDatabaseObjectType));
        }
        return structure;
    }

    private ISpecificDatabaseObject ToSpecificDatabaseObject(SpecificDatabaseObjectDto dto, string specificDatabaseObjectType)
    {
        var item = factory.CreateSpecificDatabaseObject(specificDatabaseObjectType, dto.SchemaName, dto.Name, ToSpecificDatabaseObjectProperties(dto.Properties), dto.Definition);
        item.Table = dto.TableId is { } tableId ? _tables[tableId] : null;
        item.View = dto.ViewId is { } viewId ? _views[viewId] : null;
        item.IsDefinitionReadable = dto.IsDefinitionReadable;
        return item;
    }

    private IList<ISpecificDatabaseObjectProperty> ToSpecificDatabaseObjectProperties(IEnumerable<SpecificDatabaseObjectPropertyDto> dtos) => dtos.Select(ToSpecificDatabaseObjectProperty).ToList();

    // The previous versions saved apart that the database chose the name.
    private IList<ISpecificDatabaseObjectProperty> ToConstraintProperties(IEnumerable<SpecificDatabaseObjectPropertyDto> dtos, bool? isNameGenerated)
    {
        var properties = ToSpecificDatabaseObjectProperties(dtos);
        if (isNameGenerated == true)
            properties.Add(CreateNameReplacement("IsNameGenerated", "Yes"));
        return properties;
    }

    private ISpecificDatabaseObjectProperty CreateNameReplacement(string name, string value)
    {
        var property = factory.CreateSpecificDatabaseObjectProperty(name, value);
        property.ReplacesName = true;
        return property;
    }

    private ISpecificDatabaseObjectProperty ToSpecificDatabaseObjectProperty(SpecificDatabaseObjectPropertyDto dto)
    {
        var property = factory.CreateSpecificDatabaseObjectProperty(dto.Name, dto.Value);
        property.IsReadable = dto.IsReadable;
        property.IsSql = dto.IsSql;
        property.IsMinor = dto.IsMinor;
        property.ReplacesName = dto.ReplacesName;
        return property;
    }

    private IView ToView(ViewDto dto)
    {
        var columns = dto.Columns
            .OrderBy(column => column.Position)
            .Select(ToViewColumn)
            .ToList();
        var view = factory.CreateView(dto.SchemaName, dto.Name, columns, dto.Definition);
        view.Indexes = ToIndexes(dto.Indexes);
        view.Triggers = ToTriggers(dto.Triggers);
        view.DependenciesError = dto.DependenciesError;
        _views.Add(dto.Id, view);
        return view;
    }

    private IDependencies ToDependencies(IEnumerable<DependencyDto> dtos)
    {
        var dependencies = dtos.OrderBy(dependency => dependency.Position).ToList();
        var result = factory.CreateDependencies(
            dependencies.Select(dependency => dependency.ReferencedTableId).OfType<int>().Select(id => _tables[id]).ToList(),
            dependencies.Select(dependency => dependency.ReferencedViewId).OfType<int>().Select(id => _views[id]).ToList(),
            dependencies.OfType<StoredProcedureDependencyDto>().Select(dependency => dependency.ReferencedStoredProcedureId).OfType<int>()
                .Select(id => _storedProcedures[id]).ToList(),
            dependencies.Select(dependency => dependency.ReferencedFunctionId).OfType<int>().Select(id => _functions[id]).ToList());
        foreach (var dependency in dependencies.Where(dependency => dependency.AreColumnsSearched))
        {
            var table = _tables[dependency.ReferencedTableId!.Value];
            result.UsedColumns.Add(table, dependency.UsedColumns is { } names
                ? table.Columns.Where(column => names.Contains(column.Name)).ToList()
                : null);
        }

        return result;
    }

    private IStoredProcedure ToStoredProcedure(StoredProcedureDto dto)
    {
        var parameters = dto.Parameters
            .OrderBy(parameter => parameter.Position)
            .Select(parameter => factory.CreateProcedureParameter(parameter.Name, parameter.DataType, parameter.Direction))
            .ToList();
        var procedure = factory.CreateStoredProcedure(dto.SchemaName, dto.Name, parameters, dto.Definition);
        procedure.DependenciesError = dto.DependenciesError;
        _storedProcedures.Add(dto.Id, procedure);
        return procedure;
    }

    private IFunction ToFunction(FunctionDto dto)
    {
        var function = factory.CreateFunction(dto.SchemaName, dto.Name, dto.Definition);
        function.DependenciesError = dto.DependenciesError;
        _functions.Add(dto.Id, function);
        return function;
    }

    private ITable ToTable(TableDto dto)
    {
        var columns = dto.Columns.OrderBy(column => column.Position).Select(ToColumn).ToList();
        var key = dto.Columns
            .Where(column => column.PrimaryKeyPosition is not null)
            .OrderBy(column => column.PrimaryKeyPosition)
            .Select(column => _columns[column.Id])
            .ToList();
        var primaryKey = key.Count == 0 ? null : factory.CreatePrimaryKey(dto.PrimaryKeyName, key);
        primaryKey?.SpecificDatabaseObjectProperties = ToConstraintProperties(dto.PrimaryKeyProperties, dto.IsPrimaryKeyNameGenerated);

        var table = factory.CreateTable(dto.SchemaName, dto.Name, columns, primaryKey, []);
        table.Indexes = ToIndexes(dto.Indexes);
        table.UniqueConstraints = dto.UniqueConstraints.OrderBy(constraint => constraint.Position).Select(ToUniqueConstraint).ToList();
        table.CheckConstraints = dto.CheckConstraints.OrderBy(constraint => constraint.Position).Select(ToCheckConstraint).ToList();
        table.Triggers = ToTriggers(dto.Triggers);
        table.SpecificDatabaseObjectProperties = ToSpecificDatabaseObjectProperties(dto.SpecificDatabaseObjectProperties);

        // Only the module knows the present name of this property, so it keeps the one of the previous versions.
        if (dto.PreviousCreatedFor is { } createdFor)
        {
            table.SpecificDatabaseObjectProperties.Add(CreateNameReplacement("CreatedFor", createdFor));
        }
        _tables.Add(dto.Id, table);
        return table;
    }

    private IColumn ToColumn(ColumnDto dto)
    {
        var column = factory.CreateColumn(dto.Name, dto.DataType, dto.IsNullable);
        column.ColumnDefault = dto.DefaultExpression;
        column.IsGenerated = dto.IsComputed;
        column.GenerationExpression = dto.ComputedExpression;
        column.IsAutoIncrement = dto.IsAutoIncrement;
        column.SpecificDatabaseObjectProperties = ToSpecificDatabaseObjectProperties(dto.SpecificDatabaseObjectProperties);
        _columns.Add(dto.Id, column);
        return column;
    }

    private IColumn ToViewColumn(ViewColumnDto dto)
    {
        var column = factory.CreateColumn(dto.Name, dto.DataType, dto.IsNullable);
        _viewColumns.Add(dto.Id, column);
        return column;
    }

    private IList<IIndex> ToIndexes(IEnumerable<IndexDto> dtos) => dtos.OrderBy(dto => dto.Position).Select(ToIndex).ToList();

    private IIndex ToIndex(IndexDto dto)
    {
        var index = factory.CreateIndex(dto.Name, dto.IsUnique, dto.Columns.OrderBy(column => column.Position).Select(ToIndexColumn).ToList());
        index.IsFiltered = dto.IsFiltered;
        index.FilterExpression = dto.FilterExpression;
        index.Definition = dto.Definition;
        index.SpecificDatabaseObjectProperties = ToSpecificDatabaseObjectProperties(dto.SpecificDatabaseObjectProperties);
        return index;
    }

    private IIndexColumn ToIndexColumn(IndexColumnDto dto)
    {
        var column = dto.ColumnId is { } id ? _columns[id] : dto.ViewColumnId is { } viewId ? _viewColumns[viewId] : null;
        return factory.CreateIndexColumn(column, dto.Expression, dto.IsDescending);
    }

    private IUniqueConstraint ToUniqueConstraint(UniqueConstraintDto dto)
    {
        var columns = dto.Columns.OrderBy(column => column.Position).Select(column => _columns[column.ColumnId]).ToList();
        var constraint = factory.CreateUniqueConstraint(dto.Name, columns);
        constraint.SpecificDatabaseObjectProperties = ToConstraintProperties(dto.SpecificDatabaseObjectProperties, dto.IsNameGenerated);
        return constraint;
    }

    private ICheckConstraint ToCheckConstraint(CheckConstraintDto dto)
    {
        var constraint = factory.CreateCheckConstraint(dto.Name, dto.Expression);
        constraint.SpecificDatabaseObjectProperties = ToConstraintProperties(dto.SpecificDatabaseObjectProperties, dto.IsNameGenerated);
        return constraint;
    }

    private IList<ITrigger> ToTriggers(IEnumerable<TriggerDto> dtos) => dtos.OrderBy(dto => dto.Position).Select(ToTrigger).ToList();

    private ITrigger ToTrigger(TriggerDto dto)
    {
        var trigger = factory.CreateTrigger(dto.Name, dto.Timing, dto.Events, dto.Definition);
        trigger.IsEnabled = dto.IsEnabled;
        trigger.SpecificDatabaseObjectProperties = ToSpecificDatabaseObjectProperties(dto.SpecificDatabaseObjectProperties);
        return trigger;
    }

    private IForeignKey ToForeignKey(ForeignKeyDto dto)
    {
        var pairs = dto.ColumnPairs
            .OrderBy(pair => pair.Position)
            .Select(pair => (_columns[pair.SourceColumnId], _columns[pair.ReferencedColumnId]))
            .ToList();
        var foreignKey = factory.CreateForeignKey(dto.Name, _tables[dto.ReferencedTableId], pairs);
        foreignKey.DeleteRule = dto.DeleteAction;
        foreignKey.UpdateRule = dto.UpdateAction;
        foreignKey.SpecificDatabaseObjectProperties = ToConstraintProperties(dto.SpecificDatabaseObjectProperties, dto.IsNameGenerated);
        return foreignKey;
    }
}
