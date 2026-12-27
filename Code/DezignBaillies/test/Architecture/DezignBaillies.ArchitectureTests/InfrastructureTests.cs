using DezignBaillies.ArchitectureTests.Common;
using DezignBaillies.Contracts.Persistence;
using PersistenceSqlite;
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
    public void INF_003_RootOfPersistenceSqlite_MayOnlyContainContractImplementations()
    {
        var contracts = typeof(IDatabaseRepository).Assembly;
        var violations = typeof(DatabaseRepository).Assembly.GetTypes()
            .Where(type => type.Namespace == nameof(PersistenceSqlite) && !type.IsNested)
            .Where(type => type.GetInterfaces().All(contract => contract.Assembly != contracts));
        Assert.Empty(violations);
    }
}
