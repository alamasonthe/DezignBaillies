using DezignBaillies.ArchitectureTests.Common;
using Xunit;

namespace Architecture;

[Trait("Nature", "Architecture")]
public class InfrastructureTests
{
    [Fact]
    public void INF_001_InfrastructureProjects_MayOnlyReferenceContracts()
    {
        var model = new ArchitectureModel();
        model.Dependencies.MayOnlyReference(model.Infrastructure, model.Contracts);
    }

    [Fact]
    public void INF_002_InfrastructureProjects_MustNotReferenceEachOther()
    {
        var model = new ArchitectureModel();
        model.Dependencies.MustNotReferenceEachOther(model.Infrastructure);
    }
}
