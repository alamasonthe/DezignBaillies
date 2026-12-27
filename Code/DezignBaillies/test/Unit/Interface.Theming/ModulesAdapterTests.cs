using System.IO;
using DezignBaillies.Adapters;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Modules;
using ModuleProvider;
using Xunit;

namespace Unit;

public class ModulesAdapterTests
{
    [Fact]
    public async Task DiscoveryMatchesByManifestPathAndKeepsInvalidFilesVisible()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var files = new FileModuleProvider(root.FullName,
                (_, _, _) => throw new InvalidOperationException("Discovery must not create contributions."));
            var catalog = new ModuleCatalog();
            var adapter = new ModulesAdapter(files, catalog);
            Assert.Empty(await adapter.LoadAsync());

            var token = TestContext.Current.CancellationToken;
            var template = Path.Combine(AppContext.BaseDirectory, "Modules", "SQLite", "module.json");
            var first = Path.Combine(root.CreateSubdirectory("A").FullName, "module.json");
            var second = Path.Combine(root.CreateSubdirectory("B").FullName, "module.json");
            File.Copy(template, first);
            File.Copy(template, second);
            await File.WriteAllTextAsync(Path.Combine(root.FullName, "module.json"), "{", token);
            var source = Assert.Single(await files.GetModulesAsync(), item => item.Info.FilePath == first);
            catalog.Modules.Add(new Module { Type = source.Type, Info = source.Info });

            var items = await adapter.LoadAsync();
            Assert.Equal(3, items.Count);
            Assert.Equal(first, Assert.Single(items, item => item.IsLoaded).FilePath);
            Assert.False(Assert.Single(items, item => item.FilePath == second).IsLoaded);
            Assert.False(Assert.Single(items, item => item.Name == root.Name).IsLoaded);
        }
        finally
        {
            root.Delete(true);
        }
    }
}
