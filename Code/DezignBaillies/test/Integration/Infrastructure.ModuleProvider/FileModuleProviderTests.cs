using System.Runtime.Loader;
using Bootstrap;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Contracts.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Contracts.ModuleFeatures.DiagramVisualization;
using DezignBaillies.Contracts.Modules;
using Microsoft.Extensions.DependencyInjection;
using ModuleProvider;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public class FileModuleProviderTests
{
    [Fact]
    public async Task SQLiteModuleIsLoadedInItsOwnContextAndWorks()
    {
        using var services = CreateServices("Modules");
        await services.InitializeModulesAsync();

        var module = Assert.Single(services.GetRequiredService<IModuleLoadReport>().Modules);
        Assert.Null(module.ErrorMessage);
        Assert.Equal("SQLite 3.x", module.ModuleInfo.Name);

        var entry = services.GetRequiredService<IFeatureCatalog>().DatabaseAnalyses["sqlite.database-analysis"];
        Assert.Equal([InterfaceTypeEnum.Wpf], entry.ContributionInfo.SupportedInterfaceTypes);
        var context = AssemblyLoadContext.GetLoadContext(entry.Instance.GetType().Assembly);
        Assert.NotSame(AssemblyLoadContext.Default, context);

        var analysis = services.GetRequiredService<IDatabaseAnalysisService>();
        var settings = analysis.CreateConnectionSettings("sqlite.database-analysis");
        settings.ConnectionSettingsJson = """{"DatabaseFilePath":":memory:"}""";
        Assert.True((await analysis.TryConnectionAsync(settings)).Success);
        Assert.Equal("main", Assert.Single((await analysis.ExtractStructureAsync(settings)).Schemas).Name);
    }

    [Fact]
    public async Task ThreeContributionTypesAreLoadedAndUsable()
    {
        using var services = CreateServices("TestModules/AllTypes");
        await services.InitializeModulesAsync();

        var structure = services.GetRequiredService<DezignBaillies.Contracts.IEntityFactory>().CreateDatabaseStructure([]);
        var generation = services.GetRequiredService<IDiagramGenerationService>();
        var visualization = services.GetRequiredService<IDiagramVisualizationService>();

        Assert.NotEmpty(services.GetRequiredService<IDatabaseAnalysisService>()
            .CreateConnectionSettings("all.analysis").ConnectionSettingsJson);
        var diagram = await generation.GenerateDiagramAsync("all.generation", structure);
        Assert.Equal("diagram", await visualization.GetViewerAsync("all.visualization", diagram, InterfaceTypeEnum.Wpf));
    }

    [Fact]
    public async Task BrokenContributionsDoNotBlockTheOthersOfTheSameModule()
    {
        using var services = CreateServices("TestModules/Partial");
        await services.InitializeModulesAsync();

        var module = Assert.Single(services.GetRequiredService<IModuleLoadReport>().Modules);
        Assert.Null(module.ErrorMessage);
        Assert.Equal(10, module.Contributions.Count);
        CheckError(module, "partial.missing-assembly", "'Missing.dll' was not found");
        CheckError(module, "partial.invalid-assembly", "module.json");
        CheckError(module, "partial.outside-assembly", "Invalid assembly name");
        CheckError(module, "partial.missing-class", "'Integration.Missing' was not found");
        CheckError(module, "partial.failing-class", "The constructor failed.");
        CheckError(module, "partial.unknown-type", "Unknown contribution type 'Unknown'");
        CheckError(module, "partial.unknown-interface", "Unknown interface type 'Unknown'");
        CheckError(module, "partial.wrong-contract", "does not implement 'IDiagramVisualization'");

        var catalog = services.GetRequiredService<IFeatureCatalog>();
        Assert.Equal("partial.generation", Assert.Single(catalog.DiagramGenerators.Keys));
        Assert.Equal("partial.visualization", Assert.Single(catalog.DiagramViewers.Keys));
    }

    [Fact]
    public async Task BrokenManifestsDoNotBlockTheOtherModules()
    {
        using var services = CreateServices("TestModules");
        await services.InitializeModulesAsync();

        var modules = services.GetRequiredService<IModuleLoadReport>().Modules;
        Assert.Equal(["AllTypes", "Partial", "Unreadable", "WithoutContributions"],
            modules.Select(module => Directory.GetParent(module.ModuleInfo.FilePath)!.Name));
        Assert.Null(modules[0].ErrorMessage);
        Assert.Null(modules[1].ErrorMessage);
        Assert.Contains("could not be read", modules[2].ErrorMessage);
        Assert.Contains("list of contributions is missing", modules[3].ErrorMessage);
    }

    [Fact]
    public async Task MissingFolderGivesAnEmptyList()
    {
        var provider = new FileModuleProvider(GetPath("MissingFolder"), _ => new object());

        Assert.Empty(await provider.LoadModulesAsync());
    }

    private static ServiceProvider CreateServices(string folder)
    {
        var services = new ServiceCollection().Initialize();
        services.AddSingleton<IModuleProvider>(provider => new FileModuleProvider(
            GetPath(folder), type => ActivatorUtilities.CreateInstance(provider, type)));
        return services.BuildServiceProvider();
    }

    private static string GetPath(string folder) => Path.Combine(AppContext.BaseDirectory, folder);

    private static void CheckError(IModuleLoadResult module, string contributionId, string expected)
    {
        var contribution = Assert.Single(module.Contributions, item => item.ContributionInfo.Id == contributionId);
        Assert.Null(contribution.Instance);
        Assert.Contains(expected, contribution.ErrorMessage);
    }
}
