using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Databases;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.Adapters;

/// <summary>Converts the saved DTOs to a structure of the domain.</summary>
internal class StructureAdapter(IEntityFactory factory)
{
    private IDictionary<int, ITable> _tables = new Dictionary<int, ITable>();
    private IDictionary<int, IColumn> _columns = new Dictionary<int, IColumn>();

    internal IDatabaseStructure ToStructure(IList<SchemaDto> dtos)
    {
        var schemas = dtos.OrderBy(dto => dto.Position).Select(ToSchema).ToList();

        // A foreign key can reference any table, so all tables must exist first.
        foreach (var table in dtos.SelectMany(dto => dto.Tables))
        {
            foreach (var foreignKey in table.ForeignKeys.OrderBy(dto => dto.Position))
                _tables[table.Id].ForeignKeys.Add(ToForeignKey(foreignKey));
        }

        return factory.CreateDatabaseStructure(schemas);
    }

    private ISchema ToSchema(SchemaDto dto)
    {
        var tables = dto.Tables.OrderBy(table => table.Position).Select(table => ToTable(table, dto.Name)).ToList();
        return factory.CreateSchema(dto.Id, dto.Name, tables);
    }

    private ITable ToTable(TableDto dto, string schemaName)
    {
        var columns = dto.Columns.OrderBy(column => column.Position).Select(ToColumn).ToList();
        var key = dto.Columns
            .Where(column => column.PrimaryKeyPosition is not null)
            .OrderBy(column => column.PrimaryKeyPosition)
            .Select(column => _columns[column.Id])
            .ToList();
        var primaryKey = key.Count == 0 ? null : factory.CreatePrimaryKey(dto.PrimaryKeyName, key);

        var table = factory.CreateTable(schemaName, dto.Name, columns, primaryKey, []);
        _tables.Add(dto.Id, table);
        return table;
    }

    private IColumn ToColumn(ColumnDto dto)
    {
        var column = factory.CreateColumn(dto.Name, dto.DataType, dto.IsNullable);
        _columns.Add(dto.Id, column);
        return column;
    }

    private IForeignKey ToForeignKey(ForeignKeyDto dto)
    {
        var pairs = dto.ColumnPairs
            .OrderBy(pair => pair.Position)
            .Select(pair => (_columns[pair.SourceColumnId], _columns[pair.ReferencedColumnId]))
            .ToList();
        return factory.CreateForeignKey(dto.Name, _tables[dto.ReferencedTableId], pairs);
    }
}
