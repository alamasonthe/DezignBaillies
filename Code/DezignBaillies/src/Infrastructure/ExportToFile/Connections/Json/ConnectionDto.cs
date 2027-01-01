using System.Text.Json;

namespace ExportToFile.Connections.Json;

internal class ConnectionDto
{
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required string ContributionId { get; set; }
    public required JsonElement Settings { get; set; }
}
