namespace DezignBaillies.Contracts.Databases;

public interface IDatabase
{
    int? Id { get; set; }
    string Name { get; set; }
    string? Description { get; set; }
    IConnectionSettings? ConnectionSettings { get; set; }

    /// <summary>End of the last successful analysis, or null when it is unknown.</summary>
    DateTimeOffset? LastAnalyzedAt { get; set; }

    IDatabaseStructure Structure { get; set; }
}
