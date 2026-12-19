using System.IO;
using DezignBaillies.Application.Catalog;
using ModuleProvider;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public class ModuleTests
{
    [Fact]
    public async Task DiscoverySkipsBrokenManifestsAndDoesNotLoadInactiveContributions()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var service = new FileModuleProvider(root.FullName);
            var builder = new CatalogService(service);
            var folder = Path.Combine(root.FullName, "nested");
            var nestedCatalog = new CatalogService(new FileModuleProvider(folder));
            Assert.Empty((await nestedCatalog.BuildAsync()).Modules);
            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(Path.Combine(root.FullName, "module.json"), "{", TestContext.Current.CancellationToken);
            var path = Path.Combine(folder, "module.json");
            var module = new ModuleInfo
            {
                Name = "Example",
                Assembly = "Missing.dll",
                Contributions = [new ContributionInfo { ClassName = "Example.Extractor", InterfaceType = "IDatabaseSchemaExtractor" }]
            };
            await service.SaveModuleInfoAsync(module, path);
            var catalog = await builder.BuildAsync();
            Assert.Single(catalog.Errors);
            Assert.Empty(catalog.Entries);
            Assert.Empty(catalog.Modules);
            var discovered = Assert.Single(await service.GetModulesAsync([]));
            Assert.Equal(path, discovered.FilePath);
            Assert.False(Assert.Single(discovered.Contributions).Active);

            discovered.Contributions[0].Active = true;
            await service.SaveModuleInfoAsync(discovered, path);
            var updated = await nestedCatalog.BuildAsync();
            Assert.Empty(updated.Modules);
            Assert.Empty(updated.Entries);
            Assert.Contains("Missing.dll", Assert.Single(updated.Errors));
        }
        finally
        {
            root.Delete(true);
        }
    }
}
