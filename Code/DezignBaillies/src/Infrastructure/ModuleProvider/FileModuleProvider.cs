using System.Text.Json;
using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

public class FileModuleProvider(string rootPath) : IModuleProvider
{
    public async Task<IList<IModuleInfo>> GetModuleInfosAsync()
    {
        var modules = new List<IModuleInfo>();
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        foreach (var path in DiscoverManifests(rootPath))
        {
            await using var stream = File.OpenRead(path);
            var module = await JsonSerializer.DeserializeAsync<ModuleInfo>(stream, options)
                ?? throw new JsonException($"Missing module information in '{path}'.");
            module.FilePath = path;
            modules.Add(module);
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
