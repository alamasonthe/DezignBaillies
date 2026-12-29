namespace PersistenceSqlite.Dtos;

public class DatabaseDto
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public string? ContributionId { get; set; }

    // Only the module that wrote this text knows its format. It can contain a password, so it is never saved as is.
    public string? ProtectedConnectionSettings { get; set; }

    // Readable text saved by the first versions. It is protected, then emptied, at startup.
    public string? ConnectionSettingsJson { get; set; }

    // An analyzed database can have no table.
    public bool IsAnalyzed { get; set; }

    // Unknown for the databases analyzed by the versions that did not save it.
    public DateTimeOffset? LastAnalyzedAt { get; set; }

    // Unknown until the database is opened by a version that saves it.
    public DateTimeOffset? LastOpenedAt { get; set; }
    public IList<SchemaDto> Schemas { get; set; } = [];
    public IList<StructureReadingDto> Readings { get; set; } = [];
    public IList<SpecificKindDto> SpecificKinds { get; set; } = [];
}
