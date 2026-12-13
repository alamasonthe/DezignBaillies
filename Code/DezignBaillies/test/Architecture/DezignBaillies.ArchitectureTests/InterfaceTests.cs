using DezignBaillies.ArchitectureTests.Common;
using Xunit;

namespace Architecture;

[Trait("Nature", "Architecture")]
public class InterfaceTests
{
    [Fact]
    public void INT_001_OnlyMainAppMayAlsoReferenceTheming()
    {
        var model = new ArchitectureModel();
        var app = model.Interface.Single(project => Path.GetFileName(project.FilePath) == "DezignBaillies.csproj");
        var theming = model.Interface.Single(project => Path.GetFileName(project.FilePath) == "Theming.csproj");
        var appDependencies = model.Contracts.Append(theming).ToList();
        model.Dependencies.MayOnlyReference([app], model.Bootstrap, appDependencies);
        model.Dependencies.MayOnlyReference(model.Interface.Except([app]).ToList(), model.Bootstrap, model.Contracts);
    }
}
