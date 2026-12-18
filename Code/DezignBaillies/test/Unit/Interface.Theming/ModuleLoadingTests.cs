using Bootstrap;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions.Type;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration;

[CollectionDefinition("WPF", DisableParallelization = true)]
public class WpfCollection { }

[Collection("WPF")]
[Trait("Nature", "Integration")]
public class ModuleLoadingTests
{
    [Fact]
    public async Task BootstrapResolvesSQLiteContributionsAndNativeDependencies()
    {
        var services = new ServiceCollection();
        await services.Initialize();
        using var provider = services.BuildServiceProvider();
        var catalog = provider.GetRequiredService<IModuleCatalog>();
        Assert.Empty(catalog.Errors);
        var extractor = provider.GetRequiredService<IDatabaseSchemaExtractor>();
        Assert.Same(Assert.Single(catalog.Filter<IDatabaseSchemaExtractor>()).Contribution, extractor.Info);

        var schema = await extractor.ExtractAsync("""{"DatabaseFilePath":":memory:"}""");
        Assert.Empty(schema.Tables);

        var result = new TaskCompletionSource<IConnectionPage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                result.SetResult(provider.GetRequiredService<IConnectionPage>());
            }
            catch (Exception error)
            {
                result.SetException(error);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        var page = await result.Task;
        Assert.Same(Assert.Single(catalog.Filter<IConnectionPage>()).Contribution, page.Info);
    }
}
