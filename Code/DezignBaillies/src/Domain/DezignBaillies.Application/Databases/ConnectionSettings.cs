using DezignBaillies.Contracts.Databases;

namespace DezignBaillies.Application.Databases;

public class ConnectionSettings : IConnectionSettings
{
    public int? Id { get; set; }
    public string Name { get; set; } = "";
    public required string ContributionId { get; set; }
    public required string ConnectionSettingsJson { get; set; }
}
