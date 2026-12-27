using System.IO;
using System.Text.Json.Nodes;
using Bootstrap;
using DezignBaillies.Application.Contributions;
using DezignBaillies.Contracts.Modules;
using Microsoft.Extensions.DependencyInjection;
using ModuleProvider;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public class ModuleTests
{
    [Theory]
    [InlineData("inactive")]
    [InlineData("missing")]
    [InlineData("invalid")]
    public async Task BrokenModuleLeavesNoEntriesAndDiscoveryContinues(string failure)
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var original = Path.Combine(AppContext.BaseDirectory, "Modules", "SQLite");
            var token = TestContext.Current.CancellationToken;
            var manifestPath = Path.Combine(original, "module.json");
            var template = await File.ReadAllTextAsync(manifestPath, token);
            foreach (var name in new[] { "A", "B" })
            {
                var folder = root.CreateSubdirectory(name);
                var json = JsonNode.Parse(template)!;
                json["name"] = name;
                if (name == "A")
                {
                    var page = json["contributions"]![1]!;
                    switch (failure)
                    {
                        case "inactive": page["active"] = false; break;
                        case "missing": page["assembly"] = "Missing.dll"; break;
                        case "invalid": page["className"] = "Missing.Page"; break;
                    }
                }
                await File.WriteAllTextAsync(Path.Combine(folder.FullName, "module.json"), json.ToJsonString(), token);
            }
            await File.WriteAllTextAsync(Path.Combine(root.FullName, "module.json"), "{", token);
            var services = new ServiceCollection().Initialize();
            services.AddSingleton<IModuleProvider>(new FixtureProvider(manifestPath, new FileModuleProvider(root.FullName,
                (type, info, implementation) => new Contribution
                {
                    Type = type, Info = info, ImplementationType = implementation,
                    Factory = _ => throw new InvalidOperationException("Unexpected activation.")
                })));
            using var provider = services.BuildServiceProvider();
            var catalog = await provider.InitializeModulesAsync();
            Assert.Equal("B", Assert.Single(catalog.Modules).Info.Name);
        }
        finally
        {
            root.Delete(true);
        }
    }

    // Use the deployed binaries so loaded DLLs never lock the temporary manifests.
    private class FixtureProvider(string manifestPath, IModuleProvider files) : IModuleProvider
    {
        public async Task<IList<IModuleSource>> GetModulesAsync(IList<string>? rejectedManifests = null)
        {
            var sources = await files.GetModulesAsync(rejectedManifests);
            Assert.Equal(2, sources.Count);
            foreach (var source in sources)
                source.Info.FilePath = manifestPath;
            return sources;
        }
    }
}
