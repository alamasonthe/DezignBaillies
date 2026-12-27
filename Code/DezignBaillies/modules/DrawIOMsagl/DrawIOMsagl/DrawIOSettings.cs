using System.Text.Json;
using System.Text.Json.Serialization;

namespace DrawIOMsagl;

/// <summary>Settings of the "drawio" format. A missing value keeps its default.</summary>
internal class DrawIOSettings
{
    public double TableSpacing { get; set; } = 80;
    public LinkStyleEnum LinkStyle { get; set; } = LinkStyleEnum.Orthogonal;
    public bool RoundedCorners { get; set; } = true;
    public LineJumpsEnum LineJumps { get; set; } = LineJumpsEnum.Arc;

    internal static DrawIOSettings Parse(string json)
    {
        try
        {
            var options = new JsonSerializerOptions
            {
                Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) }
            };
            var settings = JsonSerializer.Deserialize<DrawIOSettings>(json, options) ?? new DrawIOSettings();

            // The links need some room between the tables.
            if (settings.TableSpacing is < 20 or > 1000)
                throw new InvalidDataException("Invalid draw.io settings: TableSpacing must be between 20 and 1000.");

            return settings;
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"Invalid draw.io settings: the value of '{error.Path}' is not valid.", error);
        }
    }
}
