using System.Text.Json;
using System.Text.Json.Serialization;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

public class FileModuleProvider(
    string root,
    Func<ContributionTypeEnum, IContributionInfo, Type, IContribution> createContribution) : IModuleProvider
{
    private JsonSerializerOptions _options = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new JsonStringEnumConverter<ModuleTypeEnum>(allowIntegerValues: false),
            new JsonStringEnumConverter<ContributionTypeEnum>(allowIntegerValues: false)
        }
    };

    public async Task<IList<IModuleSource>> GetModulesAsync()
    {
        var modules = new List<IModuleSource>();
        if (!Directory.Exists(root))
            return modules;

        var paths = DiscoverManifests(Path.GetFullPath(root));
        foreach (var path in paths.Order(StringComparer.Ordinal))
        {
            try
            {
                await using var stream = File.OpenRead(path);
                var manifest = await JsonSerializer.DeserializeAsync<ModuleManifest>(stream, _options);
                if (manifest == null || string.IsNullOrWhiteSpace(manifest.Name) ||
                    string.IsNullOrWhiteSpace(manifest.Assembly) || manifest.Contributions == null ||
                    manifest.Contributions.Any(item => item == null || string.IsNullOrWhiteSpace(item.ClassName)))
                    throw new InvalidDataException("Invalid module manifest.");

                manifest.FilePath = path;
                modules.Add(new FileModuleSource(manifest, createContribution));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                // TODO: module loading failed -> log
                continue;
            }
        }
        return modules;
    }

    private static IEnumerable<string> DiscoverManifests(string rootPath)
    {
        var pending = new Stack<string>();
        pending.Push(rootPath);
        var options = new EnumerationOptions
        {
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = false
        };
        while (pending.TryPop(out var directory))
        {
            string[] manifests;
            try
            {
                manifests = Directory.GetFiles(directory, "module.json", options);
                foreach (var child in Directory.GetDirectories(directory, "*", options))
                    pending.Push(child);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // TODO: module loading failed -> log
                continue;
            }

            foreach (var path in manifests)
                yield return path;
        }
    }
}
