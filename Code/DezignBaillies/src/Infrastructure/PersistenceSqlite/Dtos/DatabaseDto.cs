namespace PersistenceSqlite.Dtos;

public class DatabaseDto
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public string? ContributionId { get; set; }

    // Only the module that wrote this text knows its format.
    public string? ConnectionSettingsJson { get; set; }

    // An analyzed database can have no table.
    public bool IsAnalyzed { get; set; }
    public IList<SchemaDto> Schemas { get; set; } = [];
}
