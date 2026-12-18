using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Modules;
using Xunit;

namespace Unit;

public class ModuleTests
{
    [Fact]
    public async Task DiscoverySkipsBrokenManifestsAndDoesNotLoadInactiveContributions()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var service = new ModuleService();
            var builder = new CatalogService(service);
            var folder = Path.Combine(root.FullName, "nested");
            Assert.Empty((await builder.BuildAsync(folder)).Modules);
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
            var catalog = await builder.BuildAsync(root.FullName);
            Assert.Single(catalog.Errors);
            Assert.Empty(catalog.Entries);
            var loaded = Assert.Single(catalog.Modules);
            Assert.Equal(path, loaded.FilePath);
            Assert.False(Assert.Single(loaded.Contributions).Active);

            loaded.Contributions[0].Active = true;
            await service.SaveModuleInfoAsync(loaded, path);
            var updated = await builder.BuildAsync(folder);
            Assert.Contains("Missing.dll", Assert.Single(updated.Errors));
        }
        finally
        {
            root.Delete(true);
        }
    }
}
