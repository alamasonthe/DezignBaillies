using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Modules;
using DezignBaillies.Application.Modules.Definitions;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Contributions.Type;
using DezignBaillies.Contracts.DbSchema;
using DezignBaillies.Contracts.Modules;
using Xunit;
using static DezignBaillies.Contracts.Contributions.ContributionTypeEnum;
using static DezignBaillies.Contracts.Modules.ModuleTypeEnum;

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

    private static IContribution Create(ContributionTypeEnum type) => new Contribution
    {
        Type = type, Info = new Metadata(), ImplementationType = typeof(Functions),
        Factory = _ => throw new InvalidOperationException("Unexpected activation.")
    };

    private class Provider : IModuleProvider
    {
        public IList<IModuleSource> Sources { get; set; } = [];
        public Task<IList<IModuleSource>> GetModulesAsync() => Task.FromResult(Sources);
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
        public Task<IDatabaseSchema> ExtractAsync(string connectionSettingsJson) => throw new NotSupportedException();
        public Task<string> BuildAsync(IDatabaseSchema schema) => throw new NotSupportedException();
        public Task<object?> GetViewerAsync(object diagram) => throw new NotSupportedException();
    }
}
