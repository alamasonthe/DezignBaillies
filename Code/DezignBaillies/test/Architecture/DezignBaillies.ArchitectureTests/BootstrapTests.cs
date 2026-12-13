using DezignBaillies.ArchitectureTests.Common;
using Xunit;

namespace Architecture;

[Trait("Nature", "Architecture")]
public class BootstrapTests
{
    [Fact]
    public void BST_001_Bootstrap_MayOnlyReferenceDomainAndInfrastructure()
    {
        var model = new ArchitectureModel();
        model.Dependencies.MayOnlyReference(model.Bootstrap, model.Domain, model.Infrastructure);
    }

    [Fact]
    public void BST_002_Bootstrap_MustNotReferenceInterface()
    {
        var model = new ArchitectureModel();
        model.Dependencies.MustNotReference(model.Bootstrap, model.Interface);
    }
}
