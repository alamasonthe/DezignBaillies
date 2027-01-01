using System.Text.Json;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Export;

namespace ExportToFile.Connections.Json;

internal class JsonConnectionsExport : IExport<IList<IDatabase>>
{
    public ExportFormatEnum Format { get; set; } = ExportFormatEnum.Json;

    public async Task SaveAsync(IList<IDatabase> source, string path)
    {
        var file = new ConnectionsFileDto
        {
            Connections = source.Select(ConnectionAdapter.CreateDto).ToList()
        };
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        using var content = new MemoryStream();
        await JsonSerializer.SerializeAsync(content, file, options);
        content.Position = 0;
        await FileWriter.SaveAsync(content, path);
    }
}
