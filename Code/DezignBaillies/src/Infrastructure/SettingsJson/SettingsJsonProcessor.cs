using System.Text.Json;
using System.Text.Json.Nodes;

namespace SettingsJson;

internal static class SettingsJsonProcessor
{
    internal static string? GetSection(string? defaults, string? custom, string sectionName)
    {
        return Merge(defaults, custom)[sectionName]?.ToJsonString();
    }

    internal static string? GetSetting(string? defaults, string? custom, string moduleName, string key)
    {
        var value = Merge(defaults, custom)[moduleName]?[key];
        return value is JsonValue scalar && scalar.TryGetValue<string>(out var text) ? text : null;
    }

    private static JsonObject Merge(string? defaults, string? custom)
    {
        var settings = ParseObject(defaults);
        if (custom is not null)
        {
            ApplyOverrides(settings, ParseObject(custom));
        }

        return settings;
    }

    private static JsonObject ParseObject(string? json)
    {
        if (json is null)
        {
            return new JsonObject();
        }

        return JsonNode.Parse(json) as JsonObject
            ?? throw new JsonException("Settings must contain a JSON object.");
    }

    private static void ApplyOverrides(JsonObject target, JsonObject overrides)
    {
        foreach (var (key, value) in overrides)
        {
            if (value is JsonObject source && target[key] is JsonObject destination)
            {
                ApplyOverrides(destination, source);
            }
            else
            {
                target[key] = value?.DeepClone();
            }
        }
    }

    internal static string? SetSection(string? custom, string sectionName, string payload)
    {
        var settings = ReadForUpdate(custom);
        if (settings is null || JsonNode.Parse(payload) is not JsonNode section)
        {
            return null;
        }

        settings[sectionName] = section;
        return Serialize(settings);
    }

    internal static string? SetSetting(string? custom, string moduleName, string key, string value)
    {
        var settings = ReadForUpdate(custom);
        if (settings is null)
        {
            return null;
        }

        if (!settings.TryGetPropertyValue(moduleName, out var module))
        {
            module = new JsonObject();
            settings[moduleName] = module;
        }

        if (module is not JsonObject section)
        {
            return null;
        }

        section[key] = value;
        return Serialize(settings);
    }

    private static JsonObject? ReadForUpdate(string? custom)
    {
        return string.IsNullOrWhiteSpace(custom) ? new JsonObject() : JsonNode.Parse(custom) as JsonObject;
    }

    private static string Serialize(JsonObject settings)
    {
        return settings.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }
}
