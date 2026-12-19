using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

public class FileModuleProvider(string root) : IModuleProvider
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

    public async Task<IList<IModuleSource>> GetModulesAsync(IList<string> errors)
    {
        var modules = new List<IModuleSource>();
        foreach (var path in GetModuleInfoPaths(root))
        {
            try
            {
                modules.Add(await LoadModuleInfoAsync(path));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                errors.Add($"{path}: {error.Message}");
            }
        }
        return modules;
    }

    private static IList<string> GetModuleInfoPaths(string directory)
    {
        if (!Directory.Exists(directory))
            return [];

        return Directory.EnumerateFiles(Path.GetFullPath(directory), "module.json", new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        }).Order(StringComparer.Ordinal).ToList();
    }

    private async Task<IModuleSource> LoadModuleInfoAsync(string path)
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
