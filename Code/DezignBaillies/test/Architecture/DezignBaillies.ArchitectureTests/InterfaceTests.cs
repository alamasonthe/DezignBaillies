using DezignBaillies.ArchitectureTests.Common;
using Xunit;

namespace Architecture;

[Trait("Nature", "Architecture")]
public class InterfaceTests
{
    [Fact]
    public void INT_001_InterfaceApplications_MayOnlyReferenceBootstrapContractsAndDesignSystem()
    {
        var model = new ArchitectureModel();
        var designSystem = model.Interface.Where(project => Path.GetFileName(project.FilePath) == "DesignSystem.csproj").ToList();
        Assert.Single(designSystem);

        var interfaces = model.Interface.Except(designSystem).ToList();
        model.Dependencies.MayOnlyReference(interfaces, model.Bootstrap, model.Contracts, designSystem);
        model.Dependencies.MayOnlyReference(designSystem);
    }
}
