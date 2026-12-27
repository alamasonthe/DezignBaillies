using DezignBaillies.Contracts.Databases;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.Adapters;

/// <summary>Converts a structure of the domain to the DTOs to save.</summary>
internal class StructureDtoAdapter
{
    private IDictionary<ITable, TableDto> _tables = new Dictionary<ITable, TableDto>(ReferenceEqualityComparer.Instance);
    private IDictionary<IColumn, ColumnDto> _columns = new Dictionary<IColumn, ColumnDto>(ReferenceEqualityComparer.Instance);

    internal IList<SchemaDto> ToDtos(IDatabaseStructure structure)
    {
        var schemas = structure.Schemas.Select(ToSchema).ToList();

        // A foreign key can reference any table, so all tables must exist first.
        foreach (var (table, dto) in _tables)
            dto.ForeignKeys = table.ForeignKeys.Select(ToForeignKey).ToList();

        return schemas;
    }

    private SchemaDto ToSchema(ISchema schema, int position)
    {
        return new SchemaDto
        {
            Position = position,
            Name = schema.Name,
            Tables = schema.Tables.Select(ToTable).ToList()
        };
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
