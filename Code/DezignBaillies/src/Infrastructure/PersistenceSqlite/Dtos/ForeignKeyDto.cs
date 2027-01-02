using DezignBaillies.Contracts.Structure;

namespace PersistenceSqlite.Dtos;

public class ForeignKeyDto
{
    public int Id { get; set; }
    public int TableId { get; set; }
    public int Position { get; set; }
    public required string Name { get; set; }

    // Only for the analyses of the previous versions. It is now a specific property.
    public bool? IsNameGenerated { get; set; }

    // Null when the analysis was made by a version that did not read them.
    public ReferentialActionEnum? DeleteAction { get; set; }
    public ReferentialActionEnum? UpdateAction { get; set; }
    public int ReferencedTableId { get; set; }
    public required TableDto ReferencedTable { get; set; }
    public IList<ForeignKeyColumnDto> ColumnPairs { get; set; } = [];
    public List<SpecificDatabaseObjectPropertyDto> SpecificDatabaseObjectProperties { get; set; } = [];
}
