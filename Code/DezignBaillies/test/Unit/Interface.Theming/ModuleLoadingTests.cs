using Bootstrap;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Contributions.Type;
using DezignBaillies.Contracts.DbSchema;
using Microsoft.Extensions.DependencyInjection;
using System.Runtime.Loader;
using Xunit;

namespace Integration;

[CollectionDefinition("WPF", DisableParallelization = true)]
public class WpfCollection { }

[Collection("WPF")]
[Trait("Nature", "Integration")]
public class ModuleLoadingTests
{
    [Fact]
    public async Task SQLiteLoadsBothContributionsAndCreatesPagesOnDemand()
    {
        using var provider = new ServiceCollection().Initialize().BuildServiceProvider();
        var catalog = await provider.InitializeModulesAsync();
        Assert.Same(catalog, provider.GetRequiredService<IModuleCatalog>());
        var sqlite = Assert.Single(catalog.Modules, m => m.Info.Name == "SQLite 3.x");
        var service = provider.GetRequiredService<ICatalogService>();
        var extractor = Assert.Single(service.GetContributions<IDatabaseSchemaExtractor>(), sqlite.Contributions.Contains);
        var page = Assert.Single(service.GetContributions<IConnectionPage>(), sqlite.Contributions.Contains);
        var context = AssemblyLoadContext.GetLoadContext(extractor.ImplementationType.Assembly);
        Assert.NotNull(context);
        Assert.NotSame(AssemblyLoadContext.Default, context);
        Assert.Same(context, AssemblyLoadContext.GetLoadContext(page.ImplementationType.Assembly));

        var schema = await extractor.ExecuteAsync<IDatabaseSchemaExtractor, IDatabaseSchema>(
            instance => instance.ExtractAsync("""{"DatabaseFilePath":":memory:"}"""));
        Assert.Empty(schema.Tables);

        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var first = page.CreateInstance<IConnectionPage>();
                Assert.Equal(InterfaceTypeEnum.Wpf, first.InterfaceType);
                Assert.IsAssignableFrom<System.Windows.Controls.UserControl>(first);
                first.ConnectionSettingsJson = "{}";
                var second = page.CreateInstance<IConnectionPage>();
                Assert.NotSame(first, second);
                Assert.Null(second.ConnectionSettingsJson);
                result.SetResult();
            }
            catch (Exception error)
            {
                result.SetException(error);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await result.Task;
    }
}
