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

    /// <summary>The key of the SQL texts of the structure, protected for the user. Null when these texts are not encrypted yet.</summary>
    public string? ProtectedTextKey { get; set; }

    /// <summary>What the analysis did not read completely. Null when an older version saved the analysis, empty when everything was read.</summary>
    public IList<UnreadStructurePartDto>? UnreadParts { get; set; }

    // Unknown for the databases analyzed by the versions that did not save it.
    public DateTimeOffset? LastAnalyzedAt { get; set; }

    // Unknown until the database is opened by a version that saves it.
    public DateTimeOffset? LastOpenedAt { get; set; }

    // Created and renamed with the database.
    public int OwnDisplayModelId { get; set; }
    public DisplayModelDto? OwnDisplayModel { get; set; }

    // The one of the perspectives and favorites that the user sees. It can be the one of another database.
    public int DisplayModelId { get; set; }
    public DisplayModelDto? DisplayModel { get; set; }
    public IList<TableDto> Tables { get; set; } = [];
    public IList<ViewDto> Views { get; set; } = [];
    public IList<StoredProcedureDto> StoredProcedures { get; set; } = [];
    public IList<FunctionDto> Functions { get; set; } = [];
    public IList<SpecificDatabaseObjectReadingDto> SpecificDatabaseObjectReadings { get; set; } = [];
}
