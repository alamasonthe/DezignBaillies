namespace DezignBaillies.Contracts.Databases;

public interface IConnectionSettings
{
    /// <summary>Identifier in the application database. Null until the connection is saved.</summary>
    int? Id { get; set; }

    /// <summary>Name shown to the user to recognize and select the connection.</summary>
    string Name { get; set; }

    string ContributionId { get; set; }
    string ConnectionSettingsJson { get; set; }
}
