using DezignBaillies.Contracts.Structure;

namespace PersistenceSqlite.Dtos;

public class TriggerDto
{
    public int Id { get; set; }

    // A trigger belongs to a table or to a view.
    public int? TableId { get; set; }
    public int? ViewId { get; set; }
    public int Position { get; set; }
    public required string Name { get; set; }
    public TriggerActionTimingEnum? Timing { get; set; }

    // The events are always read together, so they do not need their own table.
    public IList<TriggerEventEnum> Events { get; set; } = [];
    public bool IsEnabled { get; set; }
    public string? Definition { get; set; }
    public List<SpecificDatabaseObjectPropertyDto> SpecificDatabaseObjectProperties { get; set; } = [];
}
