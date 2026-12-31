using System.Runtime.Loader;
using Bootstrap;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.ModuleFeatures;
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
        Assert.Equal("SQLiteWPF.DatabaseAnalysis", entry.Instance.GetType().FullName);
        var context = AssemblyLoadContext.GetLoadContext(entry.Instance.GetType().Assembly);
        Assert.NotSame(AssemblyLoadContext.Default, context);

        var analysis = services.GetRequiredService<IDatabaseAnalysisService>();
        var settings = analysis.CreateConnectionSettings("sqlite.database-analysis");
        settings.ConnectionSettingsJson = """{"DatabaseFilePath":":memory:"}""";
        Assert.True((await analysis.TryConnectionAsync(settings)).Success);
        Assert.Equal("main", Assert.Single((await analysis.ExtractStructureAsync(settings)).Schemas).Name);
    }

    [Fact]
    public async Task PostgreSQLModuleIsLoadedWithItsDriver()
    {
        using var services = CreateServices("PostgreSQLModule");
        await services.InitializeModulesAsync();

        var entry = services.GetRequiredService<IFeatureCatalog>().DatabaseAnalyses["postgresql.database-analysis"];
        Assert.Equal("PostgreSQLWPF.DatabaseAnalysis", entry.Instance.GetType().FullName);

        // No server listens on this port.
        var (success, errorMessage) = await entry.Instance.TryConnectionAsync(
            """{"Server":"localhost","Port":1,"Database":"sales","UserName":"user","Password":"secret"}""");
        Assert.False(success);
        Assert.Contains("cannot be reached on port 1", errorMessage);
    }

    [Fact]
    public async Task SqlServerModuleIsLoadedWithItsNativeLibrary()
    {
        using var services = CreateServices("SqlServerModule");
        await services.InitializeModulesAsync();

        var entry = services.GetRequiredService<IFeatureCatalog>().DatabaseAnalyses["sqlserver.database-analysis"];
        Assert.Equal("SqlServerWPF.DatabaseAnalysis", entry.Instance.GetType().FullName);

        // The answer comes from the native library, which searches the instance on this computer.
        var (success, errorMessage) = await entry.Instance.TryConnectionAsync(
            """{"Server":"(localdb)\\MissingInstance","Database":"Sales"}""");
        Assert.False(success);
        Assert.Contains("error: 50", errorMessage);
    }

    [Fact]
    public async Task DrawIOModuleIsLoadedAndGeneratesADiagram()
    {
        using var services = CreateServices("DiagramModules");
        await services.InitializeModulesAsync();

        var entry = services.GetRequiredService<IFeatureCatalog>().DiagramGenerators["drawio-msagl.diagram-generation"];
        Assert.Equal(("drawio", "drawio"), (entry.ContributionInfo.Format, entry.ContributionInfo.FileExtension));

        // Two linked tables make the module load MSAGL from its own folder.
        var factory = services.GetRequiredService<DezignBaillies.Contracts.IEntityFactory>();
        var id = factory.CreateColumn("Id", "INTEGER", false);
        var parents = factory.CreateTable("main", "Parents", [id], factory.CreatePrimaryKey(null, [id]), []);
        var parentId = factory.CreateColumn("ParentId", "INTEGER", false);
        var children = factory.CreateTable("main", "Children", [parentId], null, [factory.CreateForeignKey("FK", parents, [(parentId, id)])]);
        var structure = factory.CreateDatabaseStructure([factory.CreateSchema(null, "main", [parents, children], [], [], [])]);

        var content = services.GetRequiredService<IDiagramContentService>().GetContent(structure, null, ColumnDisplayEnum.All, new HashSet<(string SchemaName, string TableName, string ColumnName)>());
        var diagram = await services.GetRequiredService<IDiagramGenerationService>().GenerateDiagramAsync(entry.ContributionInfo.Id, content, new DiagramOptions());
        Assert.StartsWith("<mxfile>", diagram);
        Assert.Contains("table2.1", diagram);
    }

    [Fact]
    public async Task ViewerModuleIsLoadedWithTheFormatOfTheGenerator()
    {
        using var services = CreateServices("DiagramModules");
        await services.InitializeModulesAsync();

        var catalog = services.GetRequiredService<IFeatureCatalog>();
        var viewer = Assert.Single(catalog.DiagramViewers).Value;
        Assert.Equal("drawio-wpf.diagram-visualization", viewer.ContributionInfo.Id);
        Assert.Equal(Assert.Single(catalog.DiagramGenerators).Value.ContributionInfo.Format, viewer.ContributionInfo.Format);
    }

    [Fact]
    public async Task EveryContributionTypeIsLoadedAndUsable()
    {
        using var services = CreateServices("TestModules/AllTypes");
        await services.InitializeModulesAsync();

        var structure = services.GetRequiredService<DezignBaillies.Contracts.IEntityFactory>().CreateDatabaseStructure([]);
        var generation = services.GetRequiredService<IDiagramGenerationService>();
        var visualization = services.GetRequiredService<IDiagramVisualizationService>();

        Assert.NotEmpty(services.GetRequiredService<IDatabaseAnalysisService>()
            .CreateConnectionSettings("all.analysis").ConnectionSettingsJson);
        var diagram = await generation.GenerateDiagramAsync("all.generation", new DiagramContent { Structure = structure }, new DiagramOptions());
        var generator = services.GetRequiredService<IFeatureCatalog>().DiagramGenerators["all.generation"].ContributionInfo;
        Assert.Equal(("test", "txt"), (generator.Format, generator.FileExtension));
        Assert.Equal("diagram", await visualization.GetViewerAsync("all.visualization", diagram));
        Assert.Equal(["SELECT"], GetSyntax(services, "all.analysis")!.Keywords);
    }

    [Theory]
    [InlineData("Modules", "sqlite.database-analysis", "AUTOINCREMENT")]
    [InlineData("SqlServerModule", "sqlserver.database-analysis", "SCHEMABINDING")]
    [InlineData("PostgreSQLModule", "postgresql.database-analysis", "ELSIF")]
    public async Task DatabaseModulesProvideTheSyntaxOfTheirDialect(string folder, string analysisId, string keyword)
    {
        using var services = CreateServices(folder);
        await services.InitializeModulesAsync();
        Assert.Contains(keyword, GetSyntax(services, analysisId)!.Keywords);

        // The module that knows the connection also runs the queries. It refuses these empty settings itself.
        var factory = services.GetRequiredService<DezignBaillies.Contracts.IEntityFactory>();
        var database = factory.CreateDatabase(1, "Sales", null, factory.CreateConnectionSettings(analysisId, "{}"), null);
        var (_, error) = await services.GetRequiredService<ISqlExecutionService>().ReadFirstRowsAsync(database, "main", "Orders", TestContext.Current.CancellationToken);
        Assert.NotNull(error);
        Assert.DoesNotContain("modules", error);

        // Without its syntax, a database stays usable.
        services.GetRequiredService<IFeatureCatalog>().SqlSyntaxes.Clear();
        Assert.Null(GetSyntax(services, analysisId));
    }

    private static ISqlSyntax? GetSyntax(IServiceProvider services, string analysisId)
    {
        var factory = services.GetRequiredService<DezignBaillies.Contracts.IEntityFactory>();
        return services.GetRequiredService<ISqlSyntaxService>().GetSyntax(factory.CreateDatabase(1, "Sales", null,
            factory.CreateConnectionSettings(analysisId, "{}"), null));
    }

    [Fact]
    public async Task BrokenContributionsDoNotBlockTheOthersOfTheSameModule()
    {
        using var services = CreateServices("TestModules/Partial");
        await services.InitializeModulesAsync();

        var module = Assert.Single(services.GetRequiredService<IModuleLoadReport>().Modules);
        Assert.Null(module.ErrorMessage);
        Assert.Equal(12, module.Contributions.Count);
        CheckError(module, "partial.missing-assembly", "'Missing.dll' was not found");
        CheckError(module, "partial.invalid-assembly", "module.json");
        CheckError(module, "partial.outside-assembly", "Invalid assembly name");
        CheckError(module, "partial.missing-class", "'Integration.Missing' was not found");
        CheckError(module, "partial.failing-class", "The constructor failed.");
        CheckError(module, "partial.unknown-type", "Unknown contribution type 'Unknown'");
        CheckError(module, "partial.unknown-interface", "Unknown interface type 'Unknown'");
        CheckError(module, "partial.missing-format", "The diagram format is missing.");
        CheckError(module, "partial.missing-extension", "The file extension is missing");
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
        Assert.Equal(["AllTypes", "EntryPoints", "Partial", "SQLiteCore", "Unreadable", "WithoutContributions"],
            modules.Select(module => Directory.GetParent(module.ModuleInfo.FilePath)!.Name));
        Assert.All(modules.Take(4), module => Assert.Equal(LoadStatusEnum.Loaded, module.Status));
        Assert.All(modules.Skip(4), module => Assert.Equal(LoadStatusEnum.NotLoaded, module.Status));
        Assert.Contains("could not be read", modules[4].ErrorMessage);
        Assert.Contains("list of contributions is missing", modules[5].ErrorMessage);
    }

    [Fact]
    public async Task EntryPointOfTheCurrentInterfaceIsPreferred()
    {
        using var services = CreateServices("TestModules/EntryPoints");
        await services.InitializeModulesAsync();

        var generators = services.GetRequiredService<IFeatureCatalog>().DiagramGenerators;
        Assert.Equal(["entry.both", "entry.generic"], generators.Keys.Order());
        Assert.Equal("Integration.WpfDiagramGeneration", generators["entry.both"].Instance.GetType().FullName);
        Assert.Equal("Integration.TestDiagramGeneration", generators["entry.generic"].Instance.GetType().FullName);

        var module = Assert.Single(services.GetRequiredService<IModuleLoadReport>().Modules);
        CheckError(module, "entry.unknown", "Unknown interface type 'Unknown'");
        CheckError(module, "entry.duplicate", "Several entry points use the same interface type");
        CheckError(module, "entry.empty", "list of entry points is missing");
        CheckError(module, "entry.wpf", "'Missing.dll' was not found");
    }

    [Fact]
    public async Task OtherInterfacesOnlyUseEntryPointsWithoutInterface()
    {
        using var services = CreateServices("TestModules/EntryPoints", (InterfaceTypeEnum)999);
        await services.InitializeModulesAsync();

        var generators = services.GetRequiredService<IFeatureCatalog>().DiagramGenerators;
        Assert.Equal(["entry.both", "entry.generic"], generators.Keys.Order());
        Assert.All(generators.Values, entry =>
            Assert.Equal("Integration.TestDiagramGeneration", entry.Instance.GetType().FullName));

        // Its assembly does not exist: no error proves that the application did not try to open it.
        var module = Assert.Single(services.GetRequiredService<IModuleLoadReport>().Modules);
        var incompatible = Assert.Single(module.Contributions, item => item.ContributionInfo.Id == "entry.wpf");
        Assert.Equal(LoadStatusEnum.NotCompatible, incompatible.Status);
        Assert.Null(incompatible.ErrorMessage);
        Assert.Null(incompatible.Instance);
    }

    [Fact]
    public async Task SQLiteAnalysisWorksWithoutItsWpfProject()
    {
        Assert.False(File.Exists(GetPath("TestModules/SQLiteCore/SQLiteWPF.dll")));
        using var services = CreateServices("TestModules/SQLiteCore", (InterfaceTypeEnum)999);
        await services.InitializeModulesAsync();

        var analysis = services.GetRequiredService<IDatabaseAnalysisService>();
        var settings = analysis.CreateConnectionSettings("core.analysis");
        settings.ConnectionSettingsJson = """{"DatabaseFilePath":":memory:"}""";

        Assert.True((await analysis.TryConnectionAsync(settings)).Success);
        Assert.Equal("main", Assert.Single((await analysis.ExtractStructureAsync(settings)).Schemas).Name);
        Assert.Null(analysis.GetConnectionPage(settings, null!));
    }

    [Fact]
    public async Task MissingFolderGivesAnEmptyList()
    {
        var provider = new FileModuleProvider(GetPath("MissingFolder"),
            new InterfaceContext { InterfaceType = InterfaceTypeEnum.Wpf }, _ => new object());

        Assert.Empty(await provider.LoadModulesAsync());
    }

    private static ServiceProvider CreateServices(string folder,
        InterfaceTypeEnum interfaceType = InterfaceTypeEnum.Wpf)
    {
        var services = new ServiceCollection().Initialize(interfaceType);
        services.AddSingleton<IModuleProvider>(provider => new FileModuleProvider(
            GetPath(folder), provider.GetRequiredService<IInterfaceContext>(), type => ActivatorUtilities.CreateInstance(provider, type)));
        return services.BuildServiceProvider();
    }

    private static string GetPath(string folder) => Path.Combine(AppContext.BaseDirectory, folder);

    private static void CheckError(IModuleLoadResult module, string contributionId, string expected)
    {
        var contribution = Assert.Single(module.Contributions, item => item.ContributionInfo.Id == contributionId);
        Assert.Equal(LoadStatusEnum.NotLoaded, contribution.Status);
        Assert.Null(contribution.Instance);
        Assert.Contains(expected, contribution.ErrorMessage);
    }
}
