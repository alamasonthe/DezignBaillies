using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.ModuleFeatures;

namespace TestSupport;

public class SyntaxServiceStub : ISqlSyntaxService
{
    public ISqlSyntax? GetSyntax(IDatabase database) => new SqlSyntaxStub();
}
