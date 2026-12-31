using DezignBaillies.Contracts.Structure;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.Adapters;

/// <summary>Converts a structure of the domain to the DTOs to save.</summary>
internal class StructureDtoAdapter
{
    private IDictionary<ITable, TableDto> _tables = new Dictionary<ITable, TableDto>(ReferenceEqualityComparer.Instance);
    private IDictionary<IView, ViewDto> _views = new Dictionary<IView, ViewDto>(ReferenceEqualityComparer.Instance);
    private IDictionary<IStoredProcedure, StoredProcedureDto> _storedProcedures =
        new Dictionary<IStoredProcedure, StoredProcedureDto>(ReferenceEqualityComparer.Instance);
    private IDictionary<IFunction, FunctionDto> _functions = new Dictionary<IFunction, FunctionDto>(ReferenceEqualityComparer.Instance);
    private IDictionary<IColumn, ColumnDto> _columns = new Dictionary<IColumn, ColumnDto>(ReferenceEqualityComparer.Instance);

    private IDictionary<IColumn, ViewColumnDto> _viewColumns = new Dictionary<IColumn, ViewColumnDto>(ReferenceEqualityComparer.Instance);

    internal IList<SchemaDto> ToDtos(IDatabaseStructure structure)
    {
        var schemas = structure.Schemas.Select(ToSchema).ToList();

        // A foreign key, a view, a procedure or a function can reference any object, so all of them must exist first.
        foreach (var (table, dto) in _tables)
            dto.ForeignKeys = table.ForeignKeys.Select(ToForeignKey).ToList();
        foreach (var (view, dto) in _views)
        {
            dto.AreDependenciesKnown = view.Dependencies is not null;
            dto.Dependencies = ToDependencies<ViewDependencyDto>(view.Dependencies);
        }
        foreach (var (procedure, dto) in _storedProcedures)
        {
            var calls = procedure.Dependencies?.StoredProcedures
                .Select(called => new StoredProcedureDependencyDto { ReferencedStoredProcedure = _storedProcedures[called] }) ?? [];
            dto.AreDependenciesKnown = procedure.Dependencies is not null;
            dto.Dependencies = ToDependencies(procedure.Dependencies, calls);
        }
        foreach (var (function, dto) in _functions)
        {
            dto.AreDependenciesKnown = function.Dependencies is not null;
            dto.Dependencies = ToDependencies<FunctionDependencyDto>(function.Dependencies);
        }

        return schemas;
    }

    // The tables and the views must exist first.
    internal IList<SpecificKindDto> ToSpecificKinds(IDatabaseStructure structure) => structure.SpecificKinds.Select((kind, position) => new SpecificKindDto
    {
        Position = position,
        Name = kind.Name,
        PluralName = kind.PluralName,
        State = kind.Reading.State,
        Reason = kind.Reading.Reason,
        Objects = kind.Objects.Select(ToSpecificObject).ToList()
    }).ToList();

    private SpecificObjectDto ToSpecificObject(ISpecificObject item, int position)
    {
        return new SpecificObjectDto
        {
            Position = position,
            SchemaName = item.SchemaName,
            Name = item.Name,
            Table = item.Table is null ? null : _tables[item.Table],
            View = item.View is null ? null : _views[item.View],
            Definition = item.Definition,
            IsDefinitionReadable = item.IsDefinitionReadable,
            Properties = ToSpecificProperties(item.Properties)
        };
    }

    private static List<SpecificPropertyDto> ToSpecificProperties(IEnumerable<ISpecificProperty> properties) => properties.Select(property => new SpecificPropertyDto
    {
        Name = property.Name,
        Value = property.Value,
        IsReadable = property.IsReadable,
        IsSql = property.IsSql,
        IsMinor = property.IsMinor
    }).ToList();

    private SchemaDto ToSchema(ISchema schema, int position)
    {
        return new SchemaDto
        {
            Position = position,
            Name = schema.Name,
            Tables = schema.Tables.Select(ToTable).ToList(),
            Views = schema.Views.Select(ToView).ToList(),
            StoredProcedures = schema.StoredProcedures.Select(ToStoredProcedure).ToList(),
            Functions = schema.Functions.Select(ToFunction).ToList()
        };
    }

    private IList<T> ToDependencies<T>(IDependencies? dependencies, params IEnumerable<T> others) where T : DependencyDto, new()
    {
        var tables = dependencies?.Tables.Select(table => new T
        {
            ReferencedTable = _tables[table],
            AreColumnsSearched = dependencies.UsedColumns.TryGetValue(table, out var columns),
            UsedColumns = columns?.Select(column => column.Name).ToList()
        }) ?? [];
        var views = dependencies?.Views.Select(view => new T { ReferencedView = _views[view] }) ?? [];
        var functions = dependencies?.Functions.Select(function => new T { ReferencedFunction = _functions[function] }) ?? [];
        var dtos = tables.Concat(views).Concat(functions).Concat(others).ToList();
        foreach (var (position, dto) in dtos.Index())
            dto.Position = position;

        return dtos;
    }

    private ViewDto ToView(IView view, int position)
    {
        var dto = new ViewDto
        {
            Position = position,
            Name = view.Name,
            Definition = view.Definition,
            DependenciesError = view.DependenciesError,
            Columns = view.Columns.Select(ToViewColumn).ToList(),
            Triggers = view.Triggers.Select(ToTrigger).ToList()
        };
        dto.Indexes = view.Indexes.Select(ToIndex).ToList();
        _views.Add(view, dto);
        return dto;
    }

    private StoredProcedureDto ToStoredProcedure(IStoredProcedure procedure, int position)
    {
        var dto = new StoredProcedureDto
        {
            Position = position,
            Name = procedure.Name,
            Definition = procedure.Definition,
            DependenciesError = procedure.DependenciesError,
            Parameters = procedure.Parameters.Select((parameter, index) => new ProcedureParameterDto
            {
                Position = index,
                Name = parameter.Name,
                DataType = parameter.DataType,
                Direction = parameter.Direction
            }).ToList()
        };
        _storedProcedures.Add(procedure, dto);
        return dto;
    }

    private FunctionDto ToFunction(IFunction function, int position)
    {
        var dto = new FunctionDto
        {
            Position = position,
            Name = function.Name,
            Definition = function.Definition,
            DependenciesError = function.DependenciesError
        };
        _functions.Add(function, dto);
        return dto;
    }

    private TableDto ToTable(ITable table, int position)
    {
        var dto = new TableDto
        {
            Position = position,
            Name = table.Name,
            PrimaryKeyName = table.PrimaryKey?.Name,
            IsPrimaryKeyNameGenerated = table.PrimaryKey?.IsNameGenerated,
            PrimaryKeyProperties = ToSpecificProperties(table.PrimaryKey?.SpecificProperties ?? []),
            CreatedFor = table.CreatedFor,
            SpecificProperties = ToSpecificProperties(table.SpecificProperties),
            Columns = table.Columns.Select(ToColumn).ToList(),
            CheckConstraints = table.CheckConstraints.Select(ToCheckConstraint).ToList(),
            Triggers = table.Triggers.Select(ToTrigger).ToList()
        };
        dto.Indexes = table.Indexes.Select(ToIndex).ToList();
        dto.UniqueConstraints = table.UniqueConstraints.Select(ToUniqueConstraint).ToList();
        _tables.Add(table, dto);

        if (table.PrimaryKey is not null)
        {
            foreach (var (index, column) in table.PrimaryKey.Columns.Index())
                _columns[column].PrimaryKeyPosition = index;
        }

        return dto;
    }

    private ColumnDto ToColumn(IColumn column, int position)
    {
        var dto = new ColumnDto
        {
            Position = position,
            Name = column.Name,
            DataType = column.DataType,
            IsNullable = column.IsNullable,
            DefaultExpression = column.DefaultExpression,
            IsComputed = column.IsComputed,
            ComputedExpression = column.ComputedExpression,
            IsAutoIncrement = column.IsAutoIncrement,
            SpecificProperties = ToSpecificProperties(column.SpecificProperties)
        };
        _columns.Add(column, dto);
        return dto;
    }

    private ViewColumnDto ToViewColumn(IColumn column, int position)
    {
        var dto = new ViewColumnDto { Position = position, Name = column.Name, DataType = column.DataType, IsNullable = column.IsNullable };
        _viewColumns.Add(column, dto);
        return dto;
    }

    // The columns of the table or of the view must exist first.
    private IndexDto ToIndex(IIndex index, int position)
    {
        return new IndexDto
        {
            Position = position,
            Name = index.Name,
            IsUnique = index.IsUnique,
            IsFiltered = index.IsFiltered,
            FilterExpression = index.FilterExpression,
            Definition = index.Definition,
            SpecificProperties = ToSpecificProperties(index.SpecificProperties),
            Columns = index.Columns.Select((item, columnPosition) => new IndexColumnDto
            {
                Position = columnPosition,
                Column = item.Column is null ? null : _columns.TryGetValue(item.Column, out var column) ? column : null,
                ViewColumn = item.Column is null ? null : _viewColumns.TryGetValue(item.Column, out var viewColumn) ? viewColumn : null,
                Expression = item.Expression,
                IsDescending = item.IsDescending
            }).ToList()
        };
    }

    private UniqueConstraintDto ToUniqueConstraint(IUniqueConstraint constraint, int position)
    {
        return new UniqueConstraintDto
        {
            Position = position,
            Name = constraint.Name,
            IsNameGenerated = constraint.IsNameGenerated,
            SpecificProperties = ToSpecificProperties(constraint.SpecificProperties),
            Columns = constraint.Columns
                .Select((column, columnPosition) => new UniqueConstraintColumnDto { Position = columnPosition, Column = _columns[column] })
                .ToList()
        };
    }

    private static CheckConstraintDto ToCheckConstraint(ICheckConstraint constraint, int position)
    {
        return new CheckConstraintDto
        {
            Position = position,
            Name = constraint.Name,
            IsNameGenerated = constraint.IsNameGenerated,
            Expression = constraint.Expression,
            SpecificProperties = ToSpecificProperties(constraint.SpecificProperties)
        };
    }

    private static TriggerDto ToTrigger(ITrigger trigger, int position)
    {
        return new TriggerDto
        {
            Position = position,
            Name = trigger.Name,
            Timing = trigger.Timing,
            Events = trigger.Events.ToList(),
            IsEnabled = trigger.IsEnabled,
            Definition = trigger.Definition,
            SpecificProperties = ToSpecificProperties(trigger.SpecificProperties)
        };
    }

    private ForeignKeyDto ToForeignKey(IForeignKey foreignKey, int position)
    {
        return new ForeignKeyDto
        {
            Position = position,
            Name = foreignKey.Name,
            IsNameGenerated = foreignKey.IsNameGenerated,
            DeleteAction = foreignKey.DeleteAction,
            UpdateAction = foreignKey.UpdateAction,
            SpecificProperties = ToSpecificProperties(foreignKey.SpecificProperties),
            ReferencedTable = _tables[foreignKey.ReferencedTable],
            ColumnPairs = foreignKey.ColumnPairs.Select((pair, index) => new ForeignKeyColumnDto
            {
                Position = index,
                SourceColumn = _columns[pair.SourceColumn],
                ReferencedColumn = _columns[pair.ReferencedColumn]
            }).ToList()
        };
    }
}
