namespace DezignBaillies.Contracts.Databases;

public interface IConnectionSettings
{
    string ContributionId { get; set; }

    /// <summary>Settings that only the module can read, or null when this Windows account cannot decrypt them.</summary>
    string? ConnectionSettingsJson { get; set; }
}
