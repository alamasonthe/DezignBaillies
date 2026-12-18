using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Modules;

public class ModuleService : IModuleService
{
    private JsonSerializerOptions _options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter<ModuleTypeEnum>(allowIntegerValues: false) },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers =
            {
                info =>
                {
                    if (info.Type == typeof(IContributionInfo))
                        info.CreateObject = () => new ContributionInfo();
                }
            }
        }
    };

    public IList<string> GetModuleInfoPaths(string root)
    {
        if (!Directory.Exists(root))
            return [];

        return Directory.EnumerateFiles(Path.GetFullPath(root), "module.json", new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        }).Order(StringComparer.Ordinal).ToList();
    }

    public async Task<IModuleInfo> LoadModuleInfoAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        var module = await JsonSerializer.DeserializeAsync<ModuleInfo>(stream, _options);
        if (module == null || string.IsNullOrWhiteSpace(module.Name) ||
            string.IsNullOrWhiteSpace(module.Assembly) || module.Contributions == null ||
            module.Contributions.Any(item => item == null))
            throw new InvalidDataException("Invalid module manifest.");

        module.FilePath = Path.GetFullPath(path);
        return module;
    }

    public async Task SaveModuleInfoAsync(IModuleInfo module, string path)
    {
        var document = JsonSerializer.SerializeToNode(module, _options)!;
        document["filePath"] = Path.GetFileName(path);
        await File.WriteAllTextAsync(path, document.ToJsonString(_options));
    }
}
