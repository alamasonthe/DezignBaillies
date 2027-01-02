using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PersistenceSqlite.Dtos;

namespace PersistenceSqlite.EF;

/// <summary>Saves the unread parts of a structure as JSON, with the names of the enumerations.</summary>
internal class UnreadPartsConverter() : ValueConverter<IList<UnreadStructurePartDto>, string>(parts => Write(parts), text => Read(text))
{
    private static JsonSerializerOptions Options { get; set; } = new() { Converters = { new JsonStringEnumConverter() } };

    internal static string Write(IList<UnreadStructurePartDto>? parts) => JsonSerializer.Serialize(parts, Options);

    internal static IList<UnreadStructurePartDto> Read(string text) => JsonSerializer.Deserialize<List<UnreadStructurePartDto>>(text, Options)!;
}
