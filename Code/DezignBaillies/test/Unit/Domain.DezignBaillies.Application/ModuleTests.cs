using DezignBaillies.Application.Databases;
using DezignBaillies.Application.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Application.ModuleFeatures.DiagramVisualization;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Contributions;
using DezignBaillies.Application.Modules;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Contracts.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Contracts.ModuleFeatures.DiagramVisualization;
using DezignBaillies.Contracts.ModuleFeatures.Shared;
using DezignBaillies.Contracts.Databases;
using Xunit;
using static DezignBaillies.Contracts.Contributions.ContributionTypeEnum;
using static DezignBaillies.Contracts.Modules.ModuleTypeEnum;
using DezignBaillies.Contracts.Modules;

namespace Unit;

[Trait("Nature", "Unit")]
public class ModuleTests
{
    private ModuleDefinitionProvider Definitions { get; set; } = new([new DbProviderDefinition(), new SchemaProviderDefinition()]);
    private ContributionContractProvider Contracts { get; set; } = new();

    [Fact]
    public void DefinitionsSpecifyRequiredCardinalities()
    {
        var db = Definitions.GetDefinition(DbProvider)!;
        var schema = Definitions.GetDefinition(SchemaProvider)!;
        Assert.Equal(2, db.Requirements.Count);
        Assert.Equal(2, schema.Requirements.Count);
        Check(db, DatabaseSchemaExtractor, 1);
        Check(db, ConnectionPage, 1);
        Check(schema, DiagramBuilder, 1);
        Check(schema, ViewerPage, null);
        Assert.Null(Definitions.GetDefinition((ModuleTypeEnum)999));

        static void Check(IModuleDefinition definition, ContributionTypeEnum type, int? maximum)
        {
            var requirement = Assert.Single(definition.Requirements, item => item.Type == type);
            Assert.Equal(1, requirement.Minimum);
            Assert.Equal(maximum, requirement.Maximum);
        }
    }

    [Theory]
    [InlineData(DbProvider, true, DatabaseSchemaExtractor, ConnectionPage)]
    [InlineData(DbProvider, false, DatabaseSchemaExtractor)]
    [InlineData(DbProvider, false, ConnectionPage)]
    [InlineData(DbProvider, false, DatabaseSchemaExtractor, ConnectionPage, ConnectionPage)]
    [InlineData(DbProvider, false, DatabaseSchemaExtractor, DatabaseSchemaExtractor, ConnectionPage)]
    [InlineData(SchemaProvider, false, ViewerPage)]
    [InlineData(SchemaProvider, false, DiagramBuilder)]
    [InlineData(SchemaProvider, false, DiagramBuilder, DiagramBuilder, ViewerPage)]
    [InlineData(SchemaProvider, true, DiagramBuilder, ViewerPage, ViewerPage)]
    public void ValidatorChecksComposition(ModuleTypeEnum type, bool expected, params ContributionTypeEnum[] items)
    {
        var module = new Module { Type = type, Info = new Metadata(), Contributions = items.Select(Create).ToList() };
        Assert.Equal(expected, new ModuleValidator(Definitions, Contracts).IsValid(module));
    }

    [Fact]
    public void ValidatorRejectsWrongImplementationAndUnknownTypes()
    {
        var page = Create(ConnectionPage);
        var module = new Module { Type = DbProvider, Info = new Metadata(),
            Contributions = [Create(DatabaseSchemaExtractor), page] };
        var validator = new ModuleValidator(Definitions, Contracts);
        page.ImplementationType = typeof(object);
        Assert.False(validator.IsValid(module));
        page.ImplementationType = typeof(Functions);
        module.Type = (ModuleTypeEnum)999;
        Assert.False(validator.IsValid(module));
        module.Type = DbProvider;
        module.Contributions.Add(Create((ContributionTypeEnum)999));
        Assert.False(validator.IsValid(module));
    }

    [Fact]
    public async Task SearchReturnsOnlyDescriptorsOwnedByAcceptedModules()
    {
        var db = new Source(DbProvider, DatabaseSchemaExtractor, ConnectionPage, SettingsPage);
        var invalid = new Source(DbProvider, DatabaseSchemaExtractor, SettingsPage);
        var schema = new Source(SchemaProvider, DiagramBuilder, ViewerPage, SettingsPage);
        var provider = new Provider { Sources = [db, invalid, schema] };
        var service = new CatalogService(new ModuleCatalog(), provider, Definitions, Contracts,
            new ModuleValidator(Definitions, Contracts));
        Assert.Empty(service.GetContributions<ISettingsPage>());
        var catalog = await service.BuildAsync();
        Assert.Equal(2, catalog.Modules.Count);
        var pages = service.GetContributions<ISettingsPage>();
        Assert.Equal(2, pages.Count);
        Assert.Contains(pages[0], catalog.Modules.Single(m => m.Info == db.Info).Contributions);
        Assert.Contains(pages[1], catalog.Modules.Single(m => m.Info == schema.Info).Contributions);
        Assert.Single(service.GetContributions<IDatabaseSchemaExtractor>());
        provider.Sources.Clear();
        Assert.Same(catalog, await service.BuildAsync());
        Assert.Empty(service.GetContributions<ISettingsPage>());
    }

    [Fact]
    public void ResolutionUsesOnlyTheSelectedModuleAndDeclaredContract()
    {
        var selected = new Module { Type = DbProvider, Info = new Metadata(),
            Contributions = [Create(DatabaseSchemaExtractor), Create(ConnectionPage)] };
        var other = new Module { Type = DbProvider, Info = new Metadata(),
            Contributions = [Create(DatabaseSchemaExtractor), Create(ConnectionPage)] };
        var catalog = new ModuleCatalog { Modules = [other, selected] };
        var service = new CatalogService(catalog, new Provider(), Definitions, Contracts,
            new ModuleValidator(Definitions, Contracts));
        var page = (Contribution)selected.Contributions.Single(item => item.Type == ConnectionPage);
        page.Factory = _ => new Functions { InterfaceType = InterfaceTypeEnum.Wpf };

        Assert.Same(selected.Contributions[0], service.GetContribution<IDatabaseSchemaExtractor>(selected));
        Assert.Null(service.ResolvePage<ISettingsPage>(selected, InterfaceTypeEnum.Wpf));
        Assert.Null(service.ResolvePage<IConnectionPage>(selected, (InterfaceTypeEnum)999));
        Assert.NotNull(service.ResolvePage<IConnectionPage>(selected, InterfaceTypeEnum.Wpf));

        catalog.Modules.Remove(selected);
        Assert.Null(service.GetContribution<IDatabaseSchemaExtractor>(selected));
        Assert.Null(service.ResolvePage<IConnectionPage>(selected, InterfaceTypeEnum.Wpf));
    }

    [Fact]
    public void ViewerResolutionFiltersByInterfaceAndRejectsAmbiguousMatches()
    {
        var module = new Module { Type = SchemaProvider, Info = new Metadata(),
            Contributions = [Create(DiagramBuilder), Create(ViewerPage), Create(ViewerPage)] };
        var service = new CatalogService(new ModuleCatalog { Modules = [module] }, new Provider(),
            Definitions, Contracts, new ModuleValidator(Definitions, Contracts));
        var first = new Functions { InterfaceType = (InterfaceTypeEnum)999 };
        var second = new Functions { InterfaceType = InterfaceTypeEnum.Wpf };
        ((Contribution)module.Contributions[1]).Factory = _ => first;
        ((Contribution)module.Contributions[2]).Factory = _ => second;

        Assert.Same(second, service.ResolvePage<IViewerPage>(module, InterfaceTypeEnum.Wpf));
        first.InterfaceType = InterfaceTypeEnum.Wpf;
        Assert.Throws<InvalidOperationException>(() => service.ResolvePage<IViewerPage>(module, InterfaceTypeEnum.Wpf));
    }

    [Fact]
    public void SettingsContributionProvidesTheViewForTheRequestedInterface()
    {
        var settings = (Contribution)Create(SettingsPage);
        var module = new Module { Type = DbProvider, Info = new Metadata(),
            Contributions = [Create(DatabaseSchemaExtractor), Create(ConnectionPage), settings] };
        var service = new CatalogService(new ModuleCatalog { Modules = [module] }, new Provider(),
            Definitions, Contracts, new ModuleValidator(Definitions, Contracts));
        var view = new object();
        settings.Factory = _ => new Functions { InterfaceType = InterfaceTypeEnum.Wpf, SettingsView = view };

        var contribution = service.ResolvePage<ISettingsPage>(module, InterfaceTypeEnum.Wpf);
        Assert.NotNull(contribution);
        Assert.Same(view, contribution.GetSettingsPage());
    }

    [Fact]
    public async Task DiagramServicesUseTheSelectedModuleAndRequestedInterface()
    {
        var builder = (Contribution)Create(DiagramBuilder);
        var viewer = (Contribution)Create(ViewerPage);
        var module = new Module { Type = SchemaProvider, Info = new Metadata(), Contributions = [builder, viewer] };
        var catalog = new CatalogService(new ModuleCatalog { Modules = [module] }, new Provider(),
            Definitions, Contracts, new ModuleValidator(Definitions, Contracts));
        var functions = new Functions { InterfaceType = InterfaceTypeEnum.Wpf };
        builder.Factory = viewer.Factory = _ => functions;

        var structure = new DatabaseStructure();
        var diagram = await new DiagramGenerationService(catalog).BuildAsync(module, structure);
        Assert.Same(structure, functions.Structure);
        var visualization = new DiagramVisualizationService(catalog);
        Assert.Null(await visualization.GetViewerAsync(module, diagram, (InterfaceTypeEnum)999));
        Assert.Null(functions.Diagram);
        var view = await visualization.GetViewerAsync(module, diagram, InterfaceTypeEnum.Wpf);
        Assert.Same(functions.View, view);
        Assert.Same(diagram, functions.Diagram);
    }

    private static IContribution Create(ContributionTypeEnum type) => new Contribution
    {
        Type = type, Info = new Metadata(), ImplementationType = typeof(Functions),
        Factory = _ => throw new InvalidOperationException("Unexpected activation.")
    };

    private class Provider : IModuleProvider
    {
        public IList<IModuleSource> Sources { get; set; } = [];
        public Task<IList<IModuleSource>> GetModulesAsync(IList<string>? rejectedManifests = null) => Task.FromResult(Sources);
    }

    private class Source(ModuleTypeEnum type, params ContributionTypeEnum[] items) : IModuleSource
    {
        public ModuleTypeEnum Type { get; set; } = type;
        public IModuleInfo Info { get; set; } = new Metadata();
        public IList<IContribution> LoadContributions() => items.Select(Create).ToList();
    }

    private class Metadata : IModuleInfo, IContributionInfo
    {
        public string Name { get; set; } = "Example";
        public string Label { get; set; } = "Example";
        public string Description { get; set; } = "";
        public string Author { get; set; } = "";
        public string Version { get; set; } = "";
        public string FilePath { get; set; } = "";
    }

    public class Functions : IConnectionPage, IDatabaseSchemaExtractor, IDiagramBuilder, IViewerPage, ISettingsPage
    {
        public InterfaceTypeEnum InterfaceType { get; set; }
        public string? ConnectionSettingsJson { get; set; }
        public object GetConnectionPage() => throw new NotSupportedException();
        public object SettingsView { get; set; } = new();
        public object GetSettingsPage() => SettingsView;
        public string CreateEmptyConnectionSettings() => throw new NotSupportedException();
        public Task<(bool Success, string? ErrorMessage)> TryConnectionAsync(string connectionSettingsJson) => throw new NotSupportedException();
        public Task<IDatabaseStructure> ExtractAsync(string connectionSettingsJson) => throw new NotSupportedException();
        public IDatabaseStructure? Structure { get; set; }
        public object? Diagram { get; set; }
        public object View { get; set; } = new();

        public Task<string> BuildAsync(IDatabaseStructure structure)
        {
            Structure = structure;
            return Task.FromResult("diagram");
        }

        public Task<object?> GetViewerAsync(object diagram)
        {
            Diagram = diagram;
            return Task.FromResult<object?>(View);
        }
    }
}
