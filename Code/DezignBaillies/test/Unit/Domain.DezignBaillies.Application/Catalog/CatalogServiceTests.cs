using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Modules;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;
using Xunit;
using static DezignBaillies.Contracts.Contributions.ContributionTypeEnum;

namespace Unit;

[Trait("Nature", "Unit")]
public class CatalogServiceTests
{
    private FeatureCatalog Catalog { get; set; } = new();
    private ModuleLoadReport Report { get; set; } = new();
    private TestLogger Logger { get; set; } = new();

    [Fact]
    public async Task ThreeContributionTypesAreAddedToTheInjectedCatalog()
    {
        var analysis = Create("analysis", DatabaseAnalysis, new TestDatabaseAnalysis());
        var generation = Create("generation", DiagramGeneration, new TestDiagramGeneration());
        var visualization = Create("visualization", DiagramVisualization, new TestDiagramVisualization());
        var syntax = Create("syntax", SqlSyntax, new TestSqlSyntax());
        var module = CreateModule(analysis, generation, visualization, syntax);

        await BuildAsync(module);

        var entry = Catalog.DatabaseAnalyses["analysis"];
        Assert.Same(analysis.Instance, entry.Instance);
        Assert.Same(analysis.Contribution, entry.Contribution);
        Assert.Same(module.Module, entry.Module);
        Assert.Same(generation.Instance, Catalog.DiagramGenerators["generation"].Instance);
        Assert.Same(visualization.Instance, Catalog.DiagramViewers["visualization"].Instance);
        Assert.Same(syntax.Instance, Catalog.SqlSyntaxes["syntax"].Instance);
        Assert.Same(module, Assert.Single(Report.Modules));
        Assert.Null(module.ErrorMessage);
        Assert.Empty(Logger.Lines);
    }

    [Fact]
    public async Task OneModuleCanProvideSeveralContributionsOfTheSameType()
    {
        await BuildAsync(CreateModule(
            Create("first", DiagramGeneration, new TestDiagramGeneration()),
            Create("second", DiagramGeneration, new TestDiagramGeneration())));

        Assert.Equal(["first", "second"], Catalog.DiagramGenerators.Keys.Order());
    }

    [Theory]
    [InlineData("", "Label", "Description")]
    [InlineData("id", " ", "Description")]
    [InlineData("id", "Label", "")]
    public async Task IncompleteContributionIsRejected(string id, string label, string description)
    {
        var broken = Create(id, DiagramGeneration, new TestDiagramGeneration());
        broken.Contribution.Label = label;
        broken.Contribution.Description = description;

        await CheckOnlyThisContributionIsRejectedAsync(broken);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task OnlySyntaxNeedsADialect(string? dialect)
    {
        var broken = Create("broken", SqlSyntax, new TestSqlSyntax());
        broken.Contribution.SqlDialect = dialect;
        var analysis = Create("analysis", DatabaseAnalysis, new TestDatabaseAnalysis());
        analysis.Contribution.SqlDialect = dialect;

        await BuildAsync(CreateModule(broken, analysis));

        Assert.Equal((ContributionLoadStatusEnum.NotLoaded, "The SQL dialect is missing."), (broken.Status, broken.ErrorMessage));
        Assert.Empty(Catalog.SqlSyntaxes);
        Assert.Single(Catalog.DatabaseAnalyses);
    }

    [Fact]
    public async Task SyntaxCannotReuseTheIdOfAnotherType()
    {
        var syntax = Create("same", SqlSyntax, new TestSqlSyntax());
        var analysis = Create("same", DatabaseAnalysis, new TestDatabaseAnalysis());

        await BuildAsync(CreateModule(syntax, analysis));

        Assert.Equal(ContributionLoadStatusEnum.NotLoaded, analysis.Status);
        Assert.Empty(Catalog.DatabaseAnalyses);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task OnlyDiagramContributionsNeedAFormat(string? format)
    {
        var broken = Create("broken", DiagramGeneration, new TestDiagramGeneration());
        broken.Contribution.DiagramFormat = format;
        var viewer = Create("viewer", DiagramVisualization, new TestDiagramVisualization());
        viewer.Contribution.DiagramFormat = format;
        var analysis = Create("analysis", DatabaseAnalysis, new TestDatabaseAnalysis());
        analysis.Contribution.DiagramFormat = format;

        await BuildAsync(CreateModule(broken, viewer, analysis));

        Assert.Equal(ContributionLoadStatusEnum.NotLoaded, broken.Status);
        Assert.Equal("The diagram format is missing.", broken.ErrorMessage);
        Assert.Equal("The diagram format is missing.", viewer.ErrorMessage);
        Assert.Empty(Catalog.DiagramGenerators);
        Assert.Empty(Catalog.DiagramViewers);
        Assert.Single(Catalog.DatabaseAnalyses);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(".drawio")]
    [InlineData("a/b")]
    [InlineData("*")]
    public async Task OnlyGeneratorsNeedAFileExtension(string? extension)
    {
        var broken = Create("broken", DiagramGeneration, new TestDiagramGeneration());
        broken.Contribution.FileExtension = extension;
        var viewer = Create("viewer", DiagramVisualization, new TestDiagramVisualization());
        viewer.Contribution.FileExtension = extension;

        await BuildAsync(CreateModule(broken, viewer));

        Assert.Equal("The file extension is missing or contains other characters than letters and digits.", broken.ErrorMessage);
        Assert.Empty(Catalog.DiagramGenerators);
        Assert.Single(Catalog.DiagramViewers);
    }

    [Theory]
    [InlineData(DatabaseAnalysis)]
    [InlineData(DiagramGeneration)]
    [InlineData(DiagramVisualization)]
    [InlineData(SqlSyntax)]
    public async Task ContributionThatDoesNotImplementItsContractIsRejected(ContributionTypeEnum type)
    {
        await CheckOnlyThisContributionIsRejectedAsync(Create("broken", type, new object()));
    }

    [Fact]
    public async Task ContributionWithAnUnknownTypeIsRejected()
    {
        await CheckOnlyThisContributionIsRejectedAsync(Create("broken", null, new TestDiagramGeneration()));
    }

    [Fact]
    public async Task ContributionThatFailedToLoadKeepsItsReason()
    {
        var broken = Create("broken", DiagramGeneration, null);
        broken.Status = ContributionLoadStatusEnum.NotLoaded;
        broken.ErrorMessage = "Missing assembly.";

        await CheckOnlyThisContributionIsRejectedAsync(broken);

        Assert.Equal("Missing assembly.", broken.ErrorMessage);
    }

    [Fact]
    public async Task FirstContributionWinsWhenAnIdIsUsedTwiceEvenAcrossTypes()
    {
        var first = Create("same", DatabaseAnalysis, new TestDatabaseAnalysis());
        var second = Create("same", DiagramGeneration, new TestDiagramGeneration());

        await BuildAsync(CreateModule(first), CreateModule(second));

        Assert.Same(first.Instance, Catalog.DatabaseAnalyses["same"].Instance);
        Assert.Empty(Catalog.DiagramGenerators);
        Assert.Null(second.Instance);
        Assert.Contains("'same' is already used", second.ErrorMessage);
    }

    [Fact]
    public async Task IdOfARejectedContributionStaysAvailable()
    {
        var rejected = Create("same", DiagramGeneration, new object());
        var working = Create("same", DiagramGeneration, new TestDiagramGeneration());

        await BuildAsync(CreateModule(rejected, working));

        Assert.Same(working.Instance, Catalog.DiagramGenerators["same"].Instance);
    }

    [Theory]
    [InlineData("", "1.0.0")]
    [InlineData("Example", "")]
    public async Task IncompleteModuleIsRejectedWithItsContributions(string name, string version)
    {
        var contribution = Create("example", DiagramGeneration, new TestDiagramGeneration());
        var module = CreateModule(contribution);
        module.Module.Name = name;
        module.Module.Version = version;

        await BuildAsync(module);

        Assert.NotNull(module.ErrorMessage);
        Assert.Equal(ModuleLoadStatusEnum.NotLoaded, module.Status);
        Assert.Equal(ContributionLoadStatusEnum.NotLoaded, contribution.Status);
        Assert.NotNull(contribution.ErrorMessage);
        Assert.Empty(Catalog.DiagramGenerators);
    }

    [Fact]
    public async Task ModuleWithoutWorkingContributionIsRejected()
    {
        var empty = CreateModule();
        var broken = CreateModule(Create("broken", DiagramGeneration, new object()));

        await BuildAsync(empty, broken);

        Assert.All(Report.Modules, module =>
        {
            Assert.Equal(ModuleLoadStatusEnum.NotLoaded, module.Status);
            Assert.NotNull(module.ErrorMessage);
        });
    }

    [Fact]
    public async Task IncompatibleContributionIsNeitherRegisteredNorReportedAsAnError()
    {
        var incompatible = Create("incompatible", DiagramGeneration, null);
        incompatible.Status = ContributionLoadStatusEnum.NotCompatible;
        var mixed = CreateModule(incompatible, Create("working", DiagramGeneration, new TestDiagramGeneration()));
        var otherIncompatible = Create("other", DatabaseAnalysis, null);
        otherIncompatible.Status = ContributionLoadStatusEnum.NotCompatible;
        var unusable = CreateModule(otherIncompatible);

        await BuildAsync(mixed, unusable);

        Assert.Equal(ModuleLoadStatusEnum.Loaded, mixed.Status);
        Assert.Equal(ModuleLoadStatusEnum.NotCompatible, unusable.Status);
        Assert.All(Report.Modules, module => Assert.Null(module.ErrorMessage));
        Assert.Equal(ContributionLoadStatusEnum.NotCompatible, incompatible.Status);
        Assert.Null(incompatible.ErrorMessage);
        Assert.Equal("working", Assert.Single(Catalog.DiagramGenerators.Keys));
        Assert.Empty(Catalog.DatabaseAnalyses);
        Assert.Empty(Logger.Lines);
    }

    [Fact]
    public async Task ModuleWithAnErrorAndAnIncompatibleContributionIsNotLoaded()
    {
        var incompatible = Create("incompatible", DiagramGeneration, null);
        incompatible.Status = ContributionLoadStatusEnum.NotCompatible;
        var module = CreateModule(incompatible, Create("broken", DiagramGeneration, new object()));

        await BuildAsync(module);

        Assert.Equal(ModuleLoadStatusEnum.NotLoaded, module.Status);
    }

    [Fact]
    public async Task UnreadableModuleKeepsItsReasonAndDoesNotBlockTheOthers()
    {
        var unreadable = CreateModule();
        unreadable.Status = ModuleLoadStatusEnum.NotLoaded;
        unreadable.ErrorMessage = "Unreadable manifest.";
        var working = CreateModule(Create("working", DiagramGeneration, new TestDiagramGeneration()));

        await BuildAsync(unreadable, working);

        Assert.Equal("Unreadable manifest.", unreadable.ErrorMessage);
        Assert.Null(working.ErrorMessage);
        Assert.Equal([unreadable, working], Report.Modules);
        Assert.True(Catalog.DiagramGenerators.ContainsKey("working"));
        Assert.Contains("Unreadable manifest.", Assert.Single(Logger.Lines));
    }

    [Fact]
    public async Task ProviderFailureIsLoggedAndLeavesTheCatalogEmpty()
    {
        var provider = new TestModuleProvider { Error = new InvalidOperationException("Disk failure.") };

        await new CatalogService(provider, Catalog, Report, Logger).BuildAsync();

        Assert.Empty(Report.Modules);
        Assert.Contains("Disk failure.", Assert.Single(Logger.Lines));
    }

    private async Task CheckOnlyThisContributionIsRejectedAsync(TestContributionResult broken)
    {
        var module = CreateModule(
            Create("before", DatabaseAnalysis, new TestDatabaseAnalysis()),
            broken,
            Create("after", DiagramVisualization, new TestDiagramVisualization()));

        await BuildAsync(module);

        Assert.Equal(ModuleLoadStatusEnum.Loaded, module.Status);
        Assert.Equal(ContributionLoadStatusEnum.NotLoaded, broken.Status);
        Assert.Null(broken.Instance);
        Assert.False(string.IsNullOrWhiteSpace(broken.ErrorMessage));
        Assert.Null(module.ErrorMessage);
        Assert.Equal("before", Assert.Single(Catalog.DatabaseAnalyses.Keys));
        Assert.Equal("after", Assert.Single(Catalog.DiagramViewers.Keys));
        Assert.Empty(Catalog.DiagramGenerators);
        Assert.Contains(broken.ErrorMessage, Assert.Single(Logger.Lines));
    }

    private Task BuildAsync(params IModuleLoadResult[] modules)
    {
        var provider = new TestModuleProvider { Modules = modules.ToList() };
        return new CatalogService(provider, Catalog, Report, Logger).BuildAsync();
    }

    private static TestModuleResult CreateModule(params IContributionLoadResult[] contributions)
    {
        return new TestModuleResult { Contributions = contributions.ToList() };
    }

    private static TestContributionResult Create(string id, ContributionTypeEnum? type, object? instance)
    {
        return new TestContributionResult
        {
            Contribution = new TestContribution { Id = id, Type = type },
            Instance = instance
        };
    }
}
