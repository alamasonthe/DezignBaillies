using DezignBaillies.ArchitectureTests.Common;
using DezignBaillies.Contracts.Catalog;
using Xunit;

namespace Architecture;

[Trait("Nature", "Architecture")]
public class DomainTests
{
    [Fact]
    public void DOM_001_Contracts_MustNotReferenceAnyProject()
    {
        var model = new ArchitectureModel();
        model.Dependencies.MayOnlyReference(model.Contracts);
    }

    [Fact]
    public void DOM_002_OtherDomainProjects_MayOnlyReferenceDomain()
    {
        var model = new ArchitectureModel();
        model.Dependencies.MayOnlyReference(model.OtherDomainProjects, model.Domain);
    }

    [Fact]
    public void DOM_003_Contracts_MustNotDeclareClasses()
    {
        var types = typeof(IModuleCatalog).Assembly.GetTypes();
        Assert.DoesNotContain(types, type => type.IsClass &&
            !type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false));
    }
}
