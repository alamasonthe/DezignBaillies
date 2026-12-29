using DezignBaillies.Contracts.Databases;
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
            Columns = view.Columns.Select((column, index) => new ViewColumnDto
            {
                Position = index,
                Name = column.Name,
                DataType = column.DataType,
                IsNullable = column.IsNullable
            }).ToList()
        };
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
            Columns = table.Columns.Select(ToColumn).ToList()
        };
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
            IsNullable = column.IsNullable
        };
        _columns.Add(column, dto);
        return dto;
    }

    private ForeignKeyDto ToForeignKey(IForeignKey foreignKey, int position)
    {
        return new ForeignKeyDto
        {
            Position = position,
            Name = foreignKey.Name,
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
