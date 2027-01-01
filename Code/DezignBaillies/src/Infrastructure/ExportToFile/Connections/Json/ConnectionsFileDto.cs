namespace ExportToFile.Connections.Json;

internal class ConnectionsFileDto
{
    public int Version { get; set; } = 1;
    public IList<ConnectionDto> Connections { get; set; } = [];
}
